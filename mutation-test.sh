#!/bin/bash
# Runs mutation tests (Stryker.NET) on NetDaemonImpl. On demand only: not part of the build or the GitHub workflow.
# Arguments go to Stryker, for example:
#   ./mutation-test.sh                      all code
#   ./mutation-test.sh -m '**/Alarm.cs'     one file
#   ./mutation-test.sh --since:main         only files changed since main
# Reports: NetDaemonTest/StrykerOutput/<time>/reports
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet tool restore

# Put the normal test packages back afterwards, also when the run fails.
trap 'env -u MutationTesting dotnet restore NetDaemon.sln -v quiet' EXIT

# Selects the xunit package that Stryker needs, see NetDaemonTest.csproj.
export MutationTesting=true
(cd NetDaemonTest && dotnet stryker --skip-version-check "$@")
