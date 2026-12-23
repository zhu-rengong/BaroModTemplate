exit

dotnet @(
    "run"
    "--project"
    ".\ContentPackageBuilder\ContentPackageBuilder.csproj"
    "--platforms"
    "All"
    "--targets"
    "All"
    "--configuration"
    "Release"
    "--include-bin"
    "--no-pack"
    "--yes"
)
