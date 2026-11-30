# RaceSpotter

Spotter por voz para automobilismo virtual: avisa carro à esquerda, à direita, três lado a lado e pista livre. Feito para ser leve durante a corrida e falar bem em **português do Brasil**, com suporte a outros idiomas.

- **Jogos (MVP):** Automobilista 2, Assetto Corsa Competizione, iRacing e Le Mans Ultimate. Nenhum plugin é necessário.
- **Vozes:** pacotes gravados por locutores e pacotes de TTS neural pré-gerado, com efeito de rádio em tempo real.
- **Plataforma:** Windows x64, executável único (NativeAOT).

> Em desenvolvimento. Spec, plano e tarefas ficam em [`docs/specs/001-spotter-app`](docs/specs/001-spotter-app).

## Compilar

Requisitos: .NET SDK 10. Para publicar com NativeAOT, também o workload **Desenvolvimento para desktop com C++** do Visual Studio (ou Build Tools).

```powershell
dotnet build RaceSpotter.slnx -c Release
dotnet test --solution RaceSpotter.slnx -c Release
dotnet publish src/RaceSpotter.App/RaceSpotter.App.csproj -c Release -r win-x64 -o artifacts/publish/app
```

## Estrutura

| Pasta | Conteúdo |
|---|---|
| `src/RaceSpotter.Core` | Motor do spotter (geometria e máquina de estados), sem dependências |
| `src/RaceSpotter.Telemetry` | Leitura de telemetria de cada jogo |
| `src/RaceSpotter.Audio` | Pacotes de voz, mixer, efeito de rádio e saída WASAPI |
| `src/RaceSpotter.Localization` | Catálogo de frases e textos da interface |
| `src/RaceSpotter.Runtime` | Pipeline em tempo real: threads, filas e ciclo de vida |
| `src/RaceSpotter.App` | App de tray e telas de configuração (Avalonia) |
| `tools/` | `packtool` (pacotes de voz) e `rsrecorder` (gravação de telemetria) |
| `tests/` | Testes (xUnit v3) e benchmarks (BenchmarkDotNet) |
