# CLAUDE.md

Use `./build.sh` from Bash and `.\build.cmd` from Windows command prompt or PowerShell.
The first invocation needs Python, the .NET SDK, and the platform's NativeAOT toolchain.
Subsequent invocations reuse the native command until its inputs change.
Run `./build.sh --schema` to list commands or `./build.sh tui` for the interactive interface.

Read [AGENTS.md](AGENTS.md) for the repository layout, the build CLI and the F# tooling. The rules under
`.claude/rules/` apply to every change: `comments.md` for comments, `build-scripts.md` for
`./build.sh`.

Prefix shell commands with `rtk` where it is installed, for example `rtk ./build.sh test`.
