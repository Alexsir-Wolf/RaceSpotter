<p align="center"><img src="assets/icons/png/racespotter-app-128.png" width="96" height="96" alt="Logo do RaceSpotter"></p>

<h1 align="center">RaceSpotter</h1>

<p align="center"><b>Spotter por voz para simracing, leve e em português do Brasil.</b><br>
Avisa carro ao lado, três lado a lado e pista livre, como o spotter no rádio da equipe.</p>

<p align="center">
  <a href="https://github.com/Alexsir-Wolf/RaceSpotter/actions/workflows/ci.yml"><img src="https://github.com/Alexsir-Wolf/RaceSpotter/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/Alexsir-Wolf/RaceSpotter/releases"><img src="https://img.shields.io/github/v/release/Alexsir-Wolf/RaceSpotter?include_prereleases&label=vers%C3%A3o" alt="Versão"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licen%C3%A7a-MIT-blue" alt="Licença MIT"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 e 11">
</p>

<p align="center"><img src="docs/images/painel.png" width="760" alt="Painel do RaceSpotter com o radar lateral, a voz ativa e os últimos avisos"></p>

> **Em desenvolvimento.** A primeira versão (0.1.0) traz o spotter para o **Le Mans Ultimate**. Os outros jogos vêm nas próximas versões.

## O que ele faz

- **Avisa quem está ao seu lado:** "Carro na esquerda!", "Segura!" (ainda ao lado), "Limpo na direita!", "Três lado a lado, você no meio!".
- **Fala como rádio de equipe brasileira:** frases curtas, no tom do rádio de corrida, com efeito de rádio em tempo real.
- **Não atrapalha o jogo:** usa menos de 1% de CPU e fica no tray (perto do relógio) durante a corrida.
- **É rápido:** do frame do jogo até a fala começar, ~25 ms. Um aviso novo do spotter corta na hora qualquer outra fala.
- **Funciona sozinho:** detecta o jogo quando ele abre e conecta sem plugin, porque lê a telemetria que o próprio jogo publica.
- **Tem modo oval:** fala "por dentro" e "por fora" em vez de esquerda e direita.
- **Atualiza sozinho:** a versão nova é baixada em segundo plano, e você escolhe quando reiniciar, nunca no meio da corrida.

## Jogos

| Jogo | Situação |
|---|---|
| Le Mans Ultimate | ✅ disponível (0.1.0), em teste |
| Automobilista 2 | 🔜 próximas versões |
| Assetto Corsa Competizione | 🔜 próximas versões |
| iRacing | 🔜 próximas versões |

## Instalar

1. Baixe o **`RaceSpotter-win-Setup.exe`** em [Releases](https://github.com/Alexsir-Wolf/RaceSpotter/releases). Há também um zip portátil, que dispensa instalação.
2. Rode o instalador. Ele não pede administrador.
3. Abra o jogo e entre na pista. O RaceSpotter conecta sozinho, e o ícone fica no tray.

### Aviso do Windows (app sem assinatura digital)

As primeiras versões saem **sem assinatura digital** (Authenticode). Já pedimos a assinatura gratuita para projetos open source da [SignPath Foundation](https://signpath.org) (veja a [política de assinatura](#política-de-assinatura-de-código-code-signing-policy)). Enquanto ela não sai, o Windows pode reagir de duas formas:

- **SmartScreen:** aparece "O Windows protegeu o computador". Clique em **Mais informações → Executar assim mesmo**.
- **Controle Inteligente de Aplicativos** (Smart App Control), que vem ligado em algumas instalações novas do Windows 11: ele bloqueia apps sem assinatura e não oferece opção de liberar. Para usar o RaceSpotter, é preciso desligá-lo em **Segurança do Windows → Controle de aplicativos e do navegador**. No Windows, essa escolha é definitiva: depois de desligado, ele não volta a ser ligado.

### Desinstalar

- **Instalado pelo `Setup.exe`:** em **Configurações → Aplicativos → Aplicativos instalados**, procure **RaceSpotter** e clique em **Desinstalar**.
- **Zip portátil:** feche o app pelo tray e apague a pasta.
- **Configurações:** ficam em `%AppData%\RaceSpotter`. Apague essa pasta se quiser remover tudo.

Quer conferir o que está rodando? Todo instalador é gerado pelo GitHub Actions direto deste código ([workflow de release](.github/workflows/release.yml)), e você pode compilar o app você mesmo (veja [Para desenvolvedores](#para-desenvolvedores)).

## Configurar

Clique no ícone do tray para abrir as configurações.

<table>
  <tr>
    <td><img src="docs/images/spotter.png" alt="Tela Spotter: tempos, comportamento e dimensões do carro"></td>
    <td><img src="docs/images/voz.png" alt="Tela Voz e idioma: idioma da interface, pacotes de voz e frases de teste"></td>
  </tr>
  <tr>
    <td align="center"><b>Spotter:</b> tempos dos avisos, três lado a lado, modo oval e tamanho do carro</td>
    <td align="center"><b>Voz e idioma:</b> escolha a voz, ouça as frases e troque o idioma da interface</td>
  </tr>
</table>

Na tela **Áudio e rádio** ficam o volume, a intensidade do efeito de rádio, a compressão, o chiado de fundo e os bipes de abrir e fechar o rádio.

**No tray:** ligar/desligar o spotter, testar a voz, silenciar por 10 minutos e abrir as configurações.

## Vozes

| Voz | Idioma | Tipo | Licença |
|---|---|---|---|
| Faber | Português (Brasil) | TTS neural ([Piper](https://github.com/rhasspy/piper)) | CC0 |
| Joe | Inglês | TTS neural (Piper) | CC0 |

O app aceita **pacotes de voz** (`.rspack`) gravados por pessoas ou gerados por TTS. Quer emprestar sua voz ao RaceSpotter? Veja o [guia de gravação](docs/voice-packs/gravacao.md). Para gerar uma voz TTS, veja [pacotes de voz](docs/voice-packs/README.md).

## Roadmap

- [x] Spotter de carro ao lado (geometria, três lado a lado, modo oval)
- [x] Le Mans Ultimate
- [x] Vozes pt-BR e inglês, efeito de rádio, instalador e atualização automática
- [x] **0.1.0:** teste no LMU e primeira release
- [ ] Automobilista 2, Assetto Corsa Competizione e iRacing
- [ ] Mensagens de corrida: tempo de volta, posição, bandeiras, combustível ([backlog](docs/backlog.md))
- [x] Escolha do dispositivo de áudio
- [x] Perfis por jogo

## Para desenvolvedores

Feito em **.NET 10** com **NativeAOT** e interface em **Avalonia**. O caminho crítico (telemetria → spotter → áudio) não aloca memória e leva ~1 µs por frame; a saída de áudio é WASAPI própria ([ADR-004](docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md)).

```powershell
dotnet build RaceSpotter.slnx -c Release
dotnet test --solution RaceSpotter.slnx -c Release
dotnet publish src/RaceSpotter.App/RaceSpotter.App.csproj -c Release -r win-x64 -o artifacts/publish/app
```

Para publicar com NativeAOT localmente, instale também o workload **Desenvolvimento para desktop com C++** do Visual Studio (ou o Build Tools).

| Pasta | Conteúdo |
|---|---|
| `src/RaceSpotter.Core` | Motor do spotter (geometria e máquina de estados), sem dependências |
| `src/RaceSpotter.Telemetry` | Telemetria de cada jogo ([LMU](docs/telemetry/lmu.md)) |
| `src/RaceSpotter.Audio` | Pacotes de voz, mixer, efeito de rádio e saída WASAPI |
| `src/RaceSpotter.Localization` | Catálogo de frases e textos da interface |
| `src/RaceSpotter.Runtime` | Pipeline em tempo real: threads, filas e configurações |
| `src/RaceSpotter.App` | App de tray e telas de configuração |
| `catalog/` | Frases do spotter em cada idioma |
| `packs/` | Pacotes de voz oficiais |
| `assets/icons/` | Logo e ícones (SVG mestre, PNG e ICO) |
| `tools/` | `packtool` (pacotes de voz), `rsrecorder` (grava e reproduz telemetria) e `audioprobe` (latência de áudio) |
| `tests/` | Testes (xUnit v3) e benchmarks (BenchmarkDotNet) |

A documentação segue o pipeline SDD (arquitetura → PRD → SPEC-UI → plano → review):

| Documento | Conteúdo |
|---|---|
| [`docs/architecture/proposta-arquitetural.md`](docs/architecture/proposta-arquitetural.md) | Arquitetura, decisões (ADR-001 a ADR-008) e diagramas C4 |
| [`docs/prds/PRD-001-spotter-por-voz.md`](docs/prds/PRD-001-spotter-por-voz.md) | Regras (RN) e critérios de aceite (CA) do spotter |
| [`docs/prototype/SPEC-UI-001-spotter-por-voz.md`](docs/prototype/SPEC-UI-001-spotter-por-voz.md) | Telas e estados da interface |
| [`docs/plans/PLAN-001-spotter-por-voz.md`](docs/plans/PLAN-001-spotter-por-voz.md) | Tarefas, status e o que falta |
| [`docs/backlog.md`](docs/backlog.md) | Ideias que ainda vão virar PRD |

## Contribuir

Correções, novos jogos, vozes e traduções são bem-vindos.

- **Aviso errado no jogo?** Grave a sessão com o `rsrecorder` (`rsrecorder record sessao.rsrec`) e anexe o arquivo na issue: dá para reproduzir exatamente o que aconteceu.
- **Novo jogo?** Os adaptadores usam só a documentação e os SDKs oficiais de cada jogo. Cada adaptador entra com testes de 0 B no `Read` e no `Map` e com um benchmark em `tests/RaceSpotter.Benchmarks`; o `AllocationGuardTests` falha na CI se o adaptador não estiver registrado nele ou se o benchmark registrado não existir.
- **Nova voz ou idioma?** Comece pelo [catálogo de frases](catalog/spotter.json) e pelo [guia de gravação](docs/voice-packs/gravacao.md).

## Política de assinatura de código (Code signing policy)

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Assinatura de código gratuita fornecida pela SignPath.io, com certificado da SignPath Foundation. Até a aprovação, as versões saem sem assinatura.

- **Só o que sai deste repositório é assinado:** os binários são compilados pelo GitHub Actions a partir do código público, nunca numa máquina pessoal.
- **Papéis:**
  - autores (*committers*): [Alexsir-Wolf](https://github.com/Alexsir-Wolf);
  - revisores (*reviewers*): [Alexsir-Wolf](https://github.com/Alexsir-Wolf);
  - aprovação de cada release (*approvers*): [Alexsir-Wolf](https://github.com/Alexsir-Wolf).
- **Privacidade:** o RaceSpotter não envia nenhum dado para outros sistemas. A única conexão de rede é a checagem de atualização, que consulta as releases públicas deste repositório no GitHub. A telemetria do jogo é lida só na memória local e não sai do seu computador.

## Licença

[MIT](LICENSE) © 2026 Alexsir-Wolf. As vozes oficiais são CC0. Componentes de terceiros e suas licenças estão em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
