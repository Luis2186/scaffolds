; Released rules
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CONV001 | Conventions | Error | A call is an argument of another call
CONV002 | Conventions | Error | Problem responses are built only in ResultExtensions
CONV003 | Conventions | Error | An error code is Entities.Reason
CONV004 | Conventions | Error | A disabled warning needs its reason beside it
CONV005 | Conventions | Error | A suppressed message needs a justification
CONV006 | Conventions | Error | A test is not skipped
