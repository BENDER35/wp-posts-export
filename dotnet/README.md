# WpPostsExport · versión .NET

Implementación nativa para Windows (también compila y se ejecuta en Linux y
macOS) del exportador de entradas WordPress a PDF y DOCX.

- `WpPostsExport/`: aplicación de consola `net10.0`.
- `WpPostsExport.Tests/`: pruebas xUnit.

## Compilar y probar

```bash
dotnet restore WpPostsExport.Tests/WpPostsExport.Tests.csproj
dotnet test WpPostsExport.Tests/WpPostsExport.Tests.csproj -c Release
dotnet run --project WpPostsExport/WpPostsExport.csproj -c Release -- --help
```

## Publicar para Windows x64

```bash
dotnet publish WpPostsExport/WpPostsExport.csproj -c Release \
  -r win-x64 --self-contained true -p:PublishSingleFile=false \
  -p:DebugType=None -p:DebugSymbols=false -o publish/win-x64
```

El resultado es autocontenido: no requiere instalar .NET en Windows. Consulta
las guías de [Windows en español](../docs/WINDOWS.es.md),
[English](../docs/WINDOWS.en.md) o
[asturianu](../docs/WINDOWS.ast.md).
