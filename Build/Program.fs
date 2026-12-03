module Ranvier.Persistence.Build.Program

open System
open System.IO
open System.Runtime.InteropServices
open Ranvier.Build
open Ranvier.Build.Recipes
open Ranvier.Build.Tui


module Spec =
    let private findRepoRoot () : string =
        let rec searchUp (dir: string) =
            if File.Exists (Path.Combine (dir, "Ranvier.Persistence.slnx")) then
                ValueSome dir
            else
                match Directory.GetParent dir |> Option.ofObj with
                | Some parent -> searchUp parent.FullName
                | None -> ValueNone

        match searchUp AppContext.BaseDirectory with
        | ValueSome found -> found
        | ValueNone -> invalidOp "Could not locate Ranvier.Persistence.slnx above the build executable."

    let root = findRepoRoot ()
    let solution = "Ranvier.Persistence.slnx"
    let library = "src/Ranvier.Persistence/Ranvier.Persistence.fsproj"

    let adapters =
        [
            "adapters/Ranvier.Persistence.Marten/Ranvier.Persistence.Marten.fsproj"
            "adapters/Ranvier.Persistence.KurrentDB/Ranvier.Persistence.KurrentDB.fsproj"
        ]

    /// The packed projects: the library first, then the adapters that reference it.
    let packages = library :: adapters

    let sample =
        "samples/Ranvier.Persistence.Equinox/Ranvier.Persistence.Equinox.fsproj"

    let unitTests = "tests/Ranvier.Persistence.Tests/Ranvier.Persistence.Tests.fsproj"

    let aotSmoke =
        "tests/Ranvier.Persistence.AotSmoke/Ranvier.Persistence.AotSmoke.fsproj"

    let fableTests = "fable/Ranvier.Persistence.Tests.Fable"

    /// Each service-backed suite: its name, its test project, and the environment variable holding its connection.
    let services =
        [
            "marten", "tests/Ranvier.Persistence.Marten.Tests", "RANVIER_MARTEN_CONNECTION"
            "kurrentdb", "tests/Ranvier.Persistence.KurrentDB.Tests", "RANVIER_KURRENTDB_CONNECTION"
            "equinox", "tests/Ranvier.Persistence.Equinox.Tests", "RANVIER_EQUINOX_CONNECTION"
        ]

    /// The core packages a persistence package may depend on, checked for matching traced and untraced ids.
    let externalCorePackages = [ "Ranvier"; "Ranvier.Wire"; "Ranvier.Elmish" ]

    let formatSpec: Dotnet.FantomasConfig =
        {
            Root = root
            Paths = []
            BatchMaxChars = Dotnet.DefaultBatchMaxChars
        }

module Options =
    let group =
        [
            "all"
            "dotnet"
            "fable"
            "aot"
            "services"
            "marten"
            "kurrentdb"
            "equinox"
        ]
        |> List.map (fun key -> key, key)
        |> Opt.choices "--group"
        |> Opt.def "all"
        |> Opt.description "Run a CI shard or a database service"

module Stages =
    let restore =
        Dotnet.Stages.restore
            {
                Root = Spec.root
                Solution = Spec.solution
                IsolateTools = true
            }

    let build =
        Dotnet.Stages.build
            {
                Projects =
                    Spec.packages
                    @ [ Spec.sample; Spec.unitTests ]
                    @ (Spec.services
                       |> List.map (fun (_, path, _) -> path))
                ExtraArgs = [ "-m:1"; "--no-restore" ]
            }

    let installNpm =
        if OperatingSystem.IsWindows () then
            Cmd.exec "cmd.exe" [ "/d"; "/c"; "npm.cmd"; "ci"; "--ignore-scripts" ]
        else
            Cmd.exec "npm" [ "ci"; "--ignore-scripts" ]

    let npm =
        stage "install pinned npm dependencies" { installNpm }
        |> Stage.whenNot Dotnet.Opts.quick "--quick enabled"

    let checks (groupInput: Input<string>) =
        stage "persistence checks" {
            let! group = groupInput
            and! quick = Dotnet.Opts.quick

            stage "test workflow scripts" {
                Cmd.exec
                    "node"
                    [
                        "--test"
                        ".github/scripts/contrib.test.cjs"
                        ".github/scripts/packages.test.cjs"
                    ]
            }

            stage "dotnet" {
                when' (group = "all" || group = "dotnet")
                Dotnet.Stages.testTracedAndUntraced [ Spec.unitTests ]
            }

            stage "fable" {
                when' (group = "all" || group = "fable")

                stage "install pinned npm dependencies" {
                    when' (not quick)
                    installNpm
                }

                Proc.ofTask (fun _ ->
                    for path in Directory.EnumerateFiles (Path.Combine (Spec.root, "src"), "*.nuspec", SearchOption.AllDirectories) do
                        if
                            path.Split (Path.DirectorySeparatorChar)
                            |> Array.contains "obj"
                        then
                            File.Delete path

                    System.Threading.Tasks.Task.FromResult ())

                cmd $"dotnet fickl {Spec.fableTests} -e .fs.js -o dist/tests -c Release"

                stage "compile traced" {
                    env "RanvierTrace" "true"
                    cmd $"dotnet fickl {Spec.fableTests} -e .fs.js -o dist/tests-traced -c Release"
                }

                for build in [ "tests"; "tests-traced" ] do
                    for delivery in [ "inline"; "promise" ] do
                        stage $"mocha {build} ({delivery} delivery)" {
                            env "RANVIER_FABLE_DELIVERY" delivery

                            Cmd.exec
                                "node"
                                [
                                    "node_modules/mocha/bin/mocha.js"
                                    $"dist/{build}/Main.fs.js"
                                    "--timeout"
                                    "10000"
                                ]
                        }
            }

            stage "aot" {
                when' (group = "all" || group = "aot")

                for traced in [ "false"; "true" ] do
                    let output = $"artifacts/aot-{traced}"
                    let rid = RuntimeInformation.RuntimeIdentifier

                    let executable =
                        "Ranvier.Persistence.AotSmoke"
                        + (if OperatingSystem.IsWindows () then ".exe" else "")

                    cmd $"dotnet publish {Spec.aotSmoke} -c Release -r {rid} -p:RanvierTrace={traced} -o {output}"
                    Cmd.exec (Path.Combine (Spec.root, output, executable)) []
            }

            for name, project, variable in Spec.services do
                stage name {
                    when' (group = "services" || group = name)

                    Proc.ofTask (fun _ ->
                        if String.IsNullOrWhiteSpace (Environment.GetEnvironmentVariable variable) then
                            failwith $"Set {variable} to run the {name} suite. CONTRIBUTOR.md lists the containers."

                        System.Threading.Tasks.Task.FromResult ())

                    Dotnet.Stages.testTracedAndUntraced [ project ]

                    stage "persisted signal round trips" {
                        when' (name = "equinox")
                        cmd $"dotnet run --project {Spec.sample} -c Release -- ci-round-trip"
                        cmd $"dotnet run --project {Spec.sample} -c Release -p:RanvierTrace=true -- ci-traced-round-trip"
                    }
                }
        }
        |> Stage.whenNot Dotnet.Opts.skipTests "--skip-tests enabled"

    let pack =
        Cohort.Stages.packDual
            {
                Root = Spec.root
                Projects = Spec.packages
                OutputDir = "bin"
                ExternalCorePackages = Spec.externalCorePackages
            }

    let publish =
        Cohort.Stages.nugetPush
            {
                Glob = "bin/*.nupkg"
                SourceUrl = "https://api.nuget.org/v3/index.json"
            }

[<EntryPoint>]
let main argv =
    runCli argv {
        cliName "build"
        description "Ranvier.Persistence development, validation and releases"
        workdir Spec.root
        unsetEnv "MSBUILD_EXE_PATH"
        unsetEnv "MSBuildExtensionsPath"
        unsetEnv "MSBuildSDKsPath"
        unsetEnv "MSBuildLoadMicrosoftTargetsReadOnly"
        unsetEnv "MSBUILDENSURESTDOUTFORTASKPROCESSES"
        tui

        command "tools" {
            description "Restore pinned tools individually to avoid SDK tool-metadata collisions on fresh runners"
            Dotnet.Stages.restoreToolsIsolated Spec.root
        }

        command "dev" {
            let config: Cohort.DevConfig =
                {
                    Root = Spec.root
                    Solution = Spec.solution
                    CoreRanvierRootDefault = "../Ranvier"
                    ExtraSiblings = []
                }

            command "setup" {
                Stages.restore
                Stages.npm
            }

            command "local" {
                Cohort.Stages.devLocal config
                Stages.restore
            }

            command "packages" {
                Cohort.Stages.devPackages config
                Stages.restore
            }
        }

        command "build" {
            description "Build the library and unit tests"
            Stages.restore
            Stages.build
        }

        command "test" {
            alias "tests"
            description "Run the checks; --group selects a CI shard (default: all)"
            Stages.restore
            Stages.build
            Stages.checks Options.group
        }

        command "ci" {
            description "Run all CI gates locally and pack the validated libraries"
            Stages.restore
            Stages.npm
            Dotnet.Stages.fantomasCheck Spec.formatSpec
            Stages.build
            Stages.checks (Input.ret "all")
            Stages.pack
        }

        command "format" {
            description "Format F# source files (--dry-format to check without rewriting)"
            Stages.restore
            Dotnet.Stages.fantomas Spec.formatSpec
        }

        command "pack" {
            description "Pack all packages, untraced and traced, and verify them with packages.cjs"
            Stages.restore
            Stages.pack
        }

        command "publish-artifacts" {
            description "Upload previously validated packages downloaded from CI"
            Stages.publish
        }

        command "publish" {
            description "Validate, pack, and publish packages to NuGet (--dry-publish to skip upload)"
            Stages.restore
            Stages.npm
            Stages.build
            Stages.checks (Input.ret "all")
            Stages.pack
            Stages.publish
        }

        command "docs" {
            description "Build and link-check documentation (--watch to serve it)"
            Stages.restore

            stage "documentation" {
                let! watch = Opt.flag "--watch" |> Opt.alias "-w"

                Cmd.exec
                    "dotnet"
                    [
                        "run"
                        "--project"
                        "docs/docs.fsproj"
                        "--"
                        if watch then "watch" else "build"
                    ]
            }
        }

        command "audit-xml-docs" {
            description "Audit F# XML documentation with the repository SDK's compiler service"

            stage "audit sources" {
                let! flags =
                    [ "--compiler"; "--check"; "--include-generated"; "--docs" ]
                    |> Input.traverse (fun name ->
                        Opt.flag name
                        |> Input.map (fun enabled -> if enabled then Some name else None))

                and! against = Opt.stringOption "--against"
                and! paths = Arg.strings "paths"

                Cmd.exec
                    "dotnet"
                    [
                        "run"
                        "--project"
                        "Build/Audit/Audit.fsproj"
                        "--"
                        yield! List.choose id flags
                        match against with
                        | Some original ->
                            "--against"
                            original
                        | None -> ()
                        yield! paths
                    ]
            }
        }

        command "bump" {
            description "Calculate release versions with EasyBuild.ShipIt in local mode"
            ShipIt.Stages.bumpLocal Spec.root
        }

        ShipIt.Commands.shipit Spec.root
    }
