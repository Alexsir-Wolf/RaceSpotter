# Tarefas 001: RaceSpotter

- **Spec:** [spec.md](spec.md)
- **Plano:** [plan.md](plan.md)

Legenda: `[P]` = pode rodar em paralelo com as outras tarefas `[P]` da mesma fase.

## F0: Fundação
- [x] T001: Criar o repositório `Alexsir-Wolf/RaceSpotter`, com `README`, `THIRD-PARTY-NOTICES.md` (dependências e SDKs dos jogos), `.gitignore` e `.editorconfig`. `LICENSE` MIT, definido em 2026-11-30
- [x] T002: Criar a solução e os projetos da §2 do plano, com `Directory.Build.props` (net10.0, nullable, TreatWarningsAsErrors, AOT analyzers, InvariantGlobalization=false)
- [x] T003: CI no GitHub Actions: build, testes e `publish -p:PublishAot=true` falhando com warning de trimming/AOT
- [x] T004: "Hello tray" em Avalonia publicado em AOT, com tamanho e startup medidos (linha de base para RNF-08/09). Build AOT da CI, medido localmente em 2026-11-30:
  - `RaceSpotter.exe`: 21,1 MB, mais 3 DLLs nativas do Avalonia/Skia (17,9 MB), 40 MB no total
  - inicialização até o tray pronto: cerca de 160 ms com cache quente (591 ms na primeira execução)
  - no tray, ocioso: working set de 58,6 MB, private bytes de 88,8 MB, 0 ms de CPU em 10 s
  - não é um executável único: as DLLs nativas do Skia ficam ao lado do exe (ver RNF-09)

## F1: Núcleo do spotter (RF-01..08)
- [x] T010: Tipos do Core: `CarSample`, `TelemetryFrame` (pré-alocado), `FrameStatus`, `SideHint`, `SpotterCall`, `SpotterOptions`. O evento é um `SpotterCall` devolvido por `Update`, sem struct de evento separada
- [x] T011: Geometria: alinhamento pelo yaw do jogador, classificação de lado, histerese frente/trás e regra da fila indiana
- [x] T012: Estado por rival indexado por Id, com velocidade por Δpos/Δt real (independe da ordem da lista)
- [x] T013: Máquina de estados por lado (anunciado × observado) com confirmação, atraso do "livre" e tempos padrão configuráveis. O modo oval (por dentro/por fora) é resolvido na camada de voz: o Core só emite esquerda/direita
- [x] T014: Modo nativo `SideHint` (iRacing) usando a mesma máquina de estados
- [x] T015 [P]: Cenários de geometria em xUnit (por trás, pela frente, três lado a lado, fila indiana, pit, rumos diferentes)
- [x] T016 [P]: Teste CA-02 (troca de ordem da lista durante o overlap)
- [x] T017 [P]: `OverlapConfirm` e heading do rival (opcional por frame)
- [x] T018: Benchmark de `engine.Update`: com 64 carros, ~0,53–0,61 µs e 0 B por frame (meta < 5 µs). O teste `Update_nao_aloca_memoria` garante 0 B na CI

## F2: Telemetria (RF-20, RF-05..07)
- [x] T020: `ITelemetrySource` (conectar, esperar dado novo, ler sem alocar), `GameDetector` por nome de processo e `TelemetrySources`
- [x] T021: Formato `.rsrec` (gravação/leitura de frames normalizados) e ferramenta `rsrecorder` (`record` com avisos ao vivo e `replay` pelo motor)
- [ ] T022: Adaptador **AMS2**: struct, `mSequenceNumber`, posição, yaw e velocidade do jogador, oponentes, pit e replay; documentar em `docs/telemetry/ams2.md`. **Bloqueado:** falta a fonte oficial do layout (jogo não instalado)
- [ ] T023 [P]: Adaptador **ACC**: 3 MMFs, `packetId`, ids dos carros e pit do jogador e dos rivais. **Bloqueado:** falta a fonte oficial do layout
- [x] T024 [P]: Adaptador **LMU**: `LMU_Data` com trava e eventos do SDK, pit pelo id, status de sessão. O LMU não publica as dimensões do carro. Ver `docs/telemetry/lmu.md`. **Pendente:** validação no jogo com `rsrecorder`
- [ ] T025 [P]: Adaptador **iRacing**: irsdk (header, varBuf triplo, evento) e `CarLeftRight`. **Bloqueado:** falta a fonte oficial do layout
- [ ] T026: Validação de layout/versão no `TryConnect`, com aviso em vez de ler lixo. LMU: o mapeamento menor que o layout falha no `TryConnect`, e posições não finitas viram amostra inválida
- [ ] T027: Benchmark de leitura por jogo (0 B alocados). LMU: `Map` com 60 carros ≈ 0,56 µs e 0 B

## F3: Áudio (RF-11..13, RNF-01/07)
- [x] T030: **Spike S-01**: decidido WASAPI próprio com `[GeneratedComInterface]`, porque o NAudio usa interop COM clássico, incompatível com NativeAOT. Ver `docs/adr/0001-saida-de-audio.md`. Tenta `IAudioClient3` para período mínimo, com volta automática para o modo clássico
- [x] T031: Fila SPSC sem trava (telemetria → áudio) e thread de render com MMCSS "Pro Audio"
- [x] T032: Mixer com canal de voz único e interrupção por prioridade, com fade de 3 ms. Medido nesta máquina: render da fala nova p99 ≈ 9,5 ms
- [x] T033: Carga de `.rspack` (zip ou pasta) com `pack.json` lido por JSON source-gen. Os clipes ficam em `.rsop` (pacotes Opus de 20 ms com framing próprio, sem Ogg), são decodificados com Concentus (C# puro) e convertidos para a taxa do dispositivo. A `PhraseTable` resolve as reservas no carregamento (pacote → mesmo idioma → inglês), lista as frases ausentes e sorteia a variação sem repetir a anterior
- [x] T034 [P]: DSP de rádio (biquad de 300 a 3400 Hz, compressor, soft clip, chiado) e bipes de abertura/fechamento. O spotter não espera o bipe de abertura, para não atrasar o aviso
- [x] T035: Medição com `audioprobe`: do pedido até soar, p99 ≈ 24,5 ms (meta ≤ 30 ms). O motor de áudio do Windows ficou em 10 ms porque o driver não oferece período menor em modo compartilhado

## F4: Voz e idiomas (RF-10, RF-14, RF-15)
- [x] T040: `catalog/spotter.json` com 18 chaves (spotter, oval, ligar/desligar, teste de rádio) em pt-BR e en, com variações. É embutido no app (`PhraseCatalog`)
- [x] T041: PackTool `script`, `validate`, `build` (WAV → 48 kHz → corte de silêncio → Opus → `.rspack`) e `ouvir` (toca o pacote com o rádio do app)
- [x] T042: PackTool `tts` (Piper como processo externo, `piper.exe` ou `python -m piper`). A normalização a −16 LUFS (BS.1770) entra no `build`
- [x] T043: Licenças conferidas nos model cards: Faber, Cadu, Jeff e Joe são CC0; Ryan é CC BY-NC-SA (descartado). Ver `docs/voice-packs/README.md`
- [x] T044: Pacotes `ptbr-piper-faber` (148 KB) e `en-piper-joe` (135 KB) com 100% de cobertura (CA-04), gerados em `artifacts/packs/`. **Pendente:** avaliação auditiva do usuário com `packtool ouvir`
- [x] T045: Guia de gravação humana em `docs/voice-packs/gravacao.md`

## F5: UI (RF-16, RF-21, RF-22)
- [x] T050: Tray com status, ligar/desligar spotter, testar voz, silenciar por 10 minutos, abrir configurações e sair
- [x] T051: Janela de configurações (Painel com radar ao vivo, Jogos, Spotter, Voz e idioma, Áudio e rádio) fiel ao design aprovado, montada em código sem XAML. **Pendentes:** escolha do dispositivo de saída (usa o padrão do Windows) e perfis por jogo
- [ ] T052: Persistência em JSON source-gen (`%APPDATA%\RaceSpotter\settings.json`, gravação atômica com atraso de 600 ms) ✅; **falta:** perfis por jogo (hoje as configurações são globais)
- [x] T053: Textos da UI em pt-BR e en com troca em tempo real, com teste de paridade de chaves
- [x] T054: Pipeline em tempo real (`SpotterService`, plano §3): detecção do jogo a 1 Hz, thread de telemetria, motor, frase pré-resolvida por aviso (zero alocação), mixer e saída de áudio, pacotes carregados em segundo plano, histórico para a UI. **Pendente:** validação no jogo

## F6: Validação e release
- [ ] T060: Rodar os benchmarks e registrar os resultados de RNF-01..08 em máquina de referência. Parcial (build JIT, 2026-11-30):
  - só no tray, sem jogo: **0,36% de um núcleo** (RNF-03 < 1%). Antes eram 4,5%, porque a detecção enumerava os processos 5×/s; agora o app conecta tentando abrir a memória do jogo
  - working set de ~137 MB com os dois pacotes carregados (RNF-04 < 150 MB); a medição AOT está pendente
  - com a janela aberta, ~1–5% por thread; o pico do processo vem de threads temporárias de JIT e renderização
- [x] T061: Teste manual nos 4 jogos (CA-03). Roteiro em `docs/testes/manual.md`. **LMU:** 18 situações aprovadas em 2026-12-01 (Portimão, 38 carros, ~51 Hz). AMS2, ACC e iRacing ficam para quando os adaptadores existirem
- [x] T062: Empacotar com Velopack (`vpk pack`): `Setup.exe` único, zip portátil e feed de atualização; integrar `VelopackApp.Build().Run()` no início do app e a checagem de atualização no tray. A CI gera `RaceSpotter-win-Setup.exe`, o zip portátil e o feed (artefato `racespotter-instalador`)
- [x] T063: Release 0.1.0 no GitHub com o instalador, o zip portátil e os pacotes de voz como assets (tag `v0.1.0`, gerada pelo `release.yml`)
- [ ] T064: **Assinatura de código (Authenticode)** do exe e do `Setup.exe`. **Decidido:** SignPath Foundation, grátis para open source (inscrever o projeto). A 0.1.0 sai sem assinatura (a SignPath pede uma release já publicada), e a assinatura entra numa 0.1.x. README tem o aviso do SmartScreen e do Smart App Control e a política de assinatura que a SignPath exige. **Falta:** inscrição em signpath.org (você), 2FA na conta GitHub e, depois da aprovação, o passo de assinatura no `release.yml`. Motivo: o Smart App Control do Windows bloqueou o exe AOT não assinado nesta máquina e pode bloquear o app para usuários. Opções: Azure Trusted Signing (pago, barato) ou SignPath (grátis para open source)
- [x] T065: **Origem das atualizações:** decidido em 2026-11-30 tornar o repositório público (MIT). O Velopack usa as releases públicas do GitHub
