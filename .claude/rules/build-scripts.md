---
paths:
  - "Build/**"
  - "build.sh"
  - "build.cmd"
---

# Build pipeline

Use `./build.sh` from Bash and `.\build.cmd` from Windows. The launchers stamp the Build inputs,
publish the native command when they change, and forward arguments to the cached executable.

Add repository commands to `Build/Program.fs`. Reuse the stages in `Ranvier.Build.Recipes` and
declare command inputs with `Opt` and `Arg`. Keep side effects inside stages so `--schema` and
`--explain` work without executing the pipeline.

The `dev` commands configure sibling projects and restore dependencies. `test --group` selects a
CI shard. `ci` runs the database-independent gates and checks both package variants.
