<p align="center"><img src="assets/icons/png/racespotter-app-128.png" width="96" height="96" alt="Logo do RaceSpotter"></p>

<h1 align="center">RaceSpotter</h1>

Spotter por voz para automobilismo virtual: avisa carro à esquerda, à direita, três lado a lado e pista livre. É feito para pesar pouco durante a corrida e falar bem em **português do Brasil**, com suporte a outros idiomas.

| Jogo | Situação |
|---|---|
| Le Mans Ultimate | ✅ disponível, em teste |
| Automobilista 2 | 🔜 em breve |
| Assetto Corsa Competizione | 🔜 em breve |
| iRacing | 🔜 em breve |

- **Sem plugin:** lê a memória compartilhada que o próprio jogo publica.
- **Vozes:** pacotes gravados por locutores ou de TTS neural pré-gerado, com efeito de rádio em tempo real. Já vem com vozes em pt-BR e em inglês.
- **Leve:** o caminho da telemetria até o aviso leva ~1 µs por frame, a fala começa em ~25 ms e o app usa menos de 1% de CPU durante a corrida.
- **Plataforma:** Windows 10/11 x64. O instalador é único, não pede administrador e se atualiza sozinho.

> Em desenvolvimento. Spec, plano e tarefas ficam em [`docs/specs/001-spotter-app`](docs/specs/001-spotter-app).

## Instalar

Baixe o `RaceSpotter-win-Setup.exe` na página de [Releases](https://github.com/Alexsir-Wolf/RaceSpotter/releases) e rode. O RaceSpotter fica no tray (perto do relógio) e conecta sozinho quando o jogo abre.

## Compilar

Requisitos: .NET SDK 10. Para publicar com NativeAOT, também o workload **Desenvolvimento para desktop com C++** do Visual Studio (ou o Build Tools).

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
| `catalog/` | Frases do spotter em cada idioma |
| `packs/` | Pacotes de voz oficiais |
| `tools/` | `packtool` (pacotes de voz), `rsrecorder` (gravação de telemetria) e `audioprobe` (latência de áudio) |
| `tests/` | Testes (xUnit v3) e benchmarks (BenchmarkDotNet) |

## Contribuir

Correções, novos jogos, novas vozes e traduções são bem-vindos. Para gravar uma voz, veja o [guia de gravação](docs/voice-packs/gravacao.md). Para gerar uma voz TTS, veja [pacotes de voz](docs/voice-packs/README.md). Ao relatar um problema de aviso errado, anexe uma gravação feita com o `rsrecorder`.

## Licença

[MIT](LICENSE) © 2026 Alexsir-Wolf. Componentes de terceiros e suas licenças estão em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). As vozes oficiais são CC0.
