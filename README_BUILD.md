# Сборка CS2 CompReady в один автономный .exe файл

## Требования
- Windows 10 / 11 (x64)
- .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0

## Команда сборки
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=false -o ./publish
```

Готовый автономный файл `CS2CompReady.exe` появится в папке `./publish`.
