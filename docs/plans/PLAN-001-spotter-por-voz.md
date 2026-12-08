# Plano de Execução: Spotter por voz

**PRD de referência:** [docs/prds/PRD-001-spotter-por-voz.md](../prds/PRD-001-spotter-por-voz.md)
**Cliente/Produto:** RaceSpotter (open source, MIT)
**Stack:**
- .NET 10 NativeAOT (C#), Avalonia 12 (interface em código), WASAPI com `[GeneratedComInterface]`, Concentus (Opus) e Velopack
- testes com xUnit v3 na Microsoft.Testing.Platform e BenchmarkDotNet

**Autor:** Alexsir-Wolf
**Data:** 2026-12-01
**Status:** Em execução

---

## 1. Resumo executivo

Este plano importa a execução da 0.1.0 (antigo `tasks.md` da spec 001, T001 a T065, migrado em 2026-12-01) e o que falta para fechar a 0.1.x:
- **Já entregue:** a fundação, o motor do spotter, a telemetria do LMU, o áudio, a voz, a interface e a release 0.1.0. Essas tarefas estão como `Concluído`.
- **O que falta:**
  - os achados do teste no LMU;
  - a validação de layout;
  - a escolha do dispositivo de saída;
  - os perfis por jogo;
  - a versão da CI;
  - a assinatura de código;
  - as medições de desempenho;
  - os adaptadores do AMS2, do ACC e do iRacing, que estão bloqueados por falta da fonte oficial do layout.

A origem de cada tarefa no plano antigo está indicada na descrição (`origem: T0xx`).

## 2. Estratégia de entrega

**Modelo de entrega:** incremental por release 0.1.x. Cada tag `vX.Y.Z` publica pelo `release.yml` e chega aos usuários pela atualização automática (ADR-007).

**Critério geral de "pronto":** todos os `CA-XX` do PRD-001 verdes, sendo os de jogo pelo roteiro manual (`docs/testes/manual.md`) em cada jogo suportado.

**Prontidão específica:**
- A CI publica em AOT sem nenhum warning de trimming ou AOT.
- O teste `Update_nao_aloca_memoria` continua verde.
- Toda release nova passa no roteiro manual do LMU antes da tag.

## 3. Premissas e decisões

> ⚠️ **Premissa:** os adaptadores do AMS2, do ACC e do iRacing só começam quando houver a fonte oficial do layout de cada jogo. Nada é inventado por engenharia reversa (ADR-003).
> ⚠️ **Premissa:** as tarefas concluídas foram importadas como estavam. O review delas é retroativo e opcional: os testes e a validação no jogo já as cobrem.

- **Decisão:** monolito modular em camadas, com o Core puro — *referência: ADR-001*
- **Decisão:** pipeline em tempo real com threads dedicadas e zero alocação — *referência: ADR-002*
- **Decisão:** um adaptador por jogo, lendo a memória compartilhada — *referência: ADR-003*
- **Decisão:** WASAPI próprio — *referência: ADR-004*
- **Decisão:** voz pré-gerada em `.rspack` — *referência: ADR-005*
- **Decisão:** interface Avalonia em código, tray primeiro — *referência: ADR-006*
- **Decisão:** Velopack e GitHub Releases — *referência: ADR-007*
- **Decisão:** motor do spotter próprio — *referência: ADR-008*

## 4. Mapa de dependências

```mermaid
graph TD
    T01[T-01 Fundação] --> T02[T-02 Lado, Segura e livre]
    T02 --> T03[T-03 Três lado a lado]
    T02 --> T04[T-04 Robustez]
    T02 --> T05[T-05 Silêncio e pit]
    T02 --> T06[T-06 Modo oval]
    T02 --> T07[T-07 Benchmark do motor]
    T01 --> T08[T-08 Detecção e rsrecorder]
    T08 --> T09[T-09 Adaptador LMU]
    T08 --> T10[T-10 AMS2]
    T08 --> T11[T-11 ACC]
    T08 --> T12[T-12 iRacing]
    T09 --> T13[T-13 Validação de layout]
    T09 --> T14[T-14 Status no menu e eventos]
    T09 --> T15[T-15 Benchmark de leitura]
    T01 --> T16[T-16 Saída e mixer]
    T16 --> T17[T-17 Pacotes de voz]
    T16 --> T18[T-18 Rádio]
    T16 --> T19[T-19 Dispositivo de saída]
    T17 --> T20[T-20 Catálogo e PackTool]
    T20 --> T21[T-21 Pacotes oficiais]
    T09 --> T22[T-22 Pipeline e tray]
    T17 --> T22
    T22 --> T23[T-23 Configurações]
    T22 --> T24[T-24 Idioma da UI]
    T23 --> T25[T-25 Perfis por jogo]
    T22 --> T26[T-26 Release 0.1.0]
    T26 --> T27[T-27 Versão da CI]
    T26 --> T28[T-28 Assinatura]
    T22 --> T29[T-29 Desempenho e memória]
    T19 --> T30[T-30 Polimento das reviews]
    T25 --> T30
    T27 --> T30
```

## 5. Fases

### Fase 1: Fundação

**Objetivo da fase:** repositório, solução e CI publicando um app de tray em AOT.

**Critério de conclusão da fase:** a CI faz build, roda os testes e publica em AOT, e falha com qualquer warning.

---

#### T-01 — Criar repositório, solução, CI e o "hello tray" em AOT

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** nenhuma
- **Implementa:**
- **Valida:**
- **Decisões base:** ADR-001, ADR-006
- **Portas de mão única:** contrato público: licença MIT e repositório público

**Descrição:**
Origem: T001 a T004. Estes são os itens entregues:
- o repositório `Alexsir-Wolf/RaceSpotter`, com README, avisos de terceiros, `.editorconfig` e licença MIT;
- a solução com os projetos da arquitetura e o `Directory.Build.props` (net10.0, nullable, TreatWarningsAsErrors e analisadores de AOT);
- o `ci.yml`;
- um tray mínimo em Avalonia, com a linha de base medida: exe de 21,1 MB, cerca de 160 ms até o tray com cache quente e 0 ms de CPU parado.

**Critério de aceite (testável):**
- O `dotnet publish -p:PublishAot=true` passa na CI sem warnings.
- O tray abre a partir do build AOT.

**Testes a escrever:**
- *Não aplicável:* tarefa estrutural, verificada pela CI.

---

### Fase 2: Motor do spotter

**Objetivo da fase:** um motor que transforma frames em avisos corretos e não aloca memória.

**Critério de conclusão da fase:** os cenários de geometria e replay estão verdes, e o benchmark mostra 0 B por frame.

---

#### T-02 — Fatia de anúncio de lado, repetição e livre

- **Status:** Concluído
- **Complexidade:** Alta
- **Depende de:** T-01
- **Implementa:** RN-01, RN-02, RN-03, RN-04, RN-05, RN-10
- **Valida:** CA-01, CA-02, CA-03, CA-04, CA-08
- **Decisões base:** ADR-008
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T010, T011, T013 e T015. O que a fatia cobre:
- os tipos do Core (`CarSample`, `TelemetryFrame`, `FrameStatus`, `SpotterCall`, `SpotterOptions`);
- a geometria alinhada pelo rumo do jogador, com histerese;
- a máquina de estados por lado, com confirmação, espera do livre e repetição de "Segura!".

**Critério de aceite (testável):**
- Os cenários de aproximação por trás e pela frente, repetição e livre emitem a sequência esperada.
- O livre sem anúncio anterior não é emitido.

**Testes a escrever:**
- *Unit:* cenários de geometria em `RaceSpotter.Core.Tests/Spotter` (CA-01, CA-02, CA-03, CA-04, CA-08).

---

#### T-03 — Fatia de três lado a lado e fila indiana

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-02
- **Implementa:** RN-02, RN-03, RN-06
- **Valida:** CA-05, CA-06, CA-07
- **Decisões base:** ADR-008
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T011 (regra da fila indiana), T013 (confirmação de 500 ms para dois do mesmo lado) e T015.

**Critério de aceite (testável):**
- Um carro de cada lado gera "você no meio".
- Dois carros em faixas diferentes geram "dois na direita".
- A fila indiana gera um único aviso.

**Testes a escrever:**
- *Unit:* cenários de três lado a lado e fila indiana (CA-05, CA-06, CA-07).

---

#### T-04 — Fatia de robustez: estado por id, reordenação e rumo

- **Status:** Concluído
- **Complexidade:** Alta
- **Depende de:** T-02
- **Implementa:** RN-03, RN-09
- **Valida:** CA-09, CA-10
- **Decisões base:** ADR-008
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T012, T016 e T017. O que a fatia cobre:
- o estado de cada rival guardado pelo id do carro;
- a velocidade estimada por Δposição/Δt real;
- o `OverlapConfirm`;
- o rumo do rival, quando o jogo informa.

**Critério de aceite (testável):**
- A troca de ordem da lista durante a sobreposição não gera falso livre nem repetição.
- Um rival rodado não gera aviso.

**Testes a escrever:**
- *Unit:* teste de troca de ordem da lista (CA-09) e cenário de rumo divergente (CA-10).

---

#### T-05 — Fatia de silêncio automático e rivais no pit

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-02
- **Implementa:** RN-07, RN-08
- **Valida:** CA-11, CA-12
- **Decisões base:** ADR-003, ADR-008
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T011 e T024. O que a fatia cobre:
- o `FrameStatus`: fora de sessão, formação e replay;
- a velocidade mínima;
- o jogador no pit;
- o filtro de rivais no pit, casado pelo id.

**Critério de aceite (testável):**
- Cada situação do esquema do CA-11 silencia o spotter.
- Um rival no pit é ignorado com a opção ligada.

**Testes a escrever:**
- *Unit:* cenário de pit em `Core.Tests`; status e pit pelo id em `LmuMapperTests` (CA-11, CA-12).

---

#### T-06 — Fatia de modo oval

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-02
- **Implementa:** RN-05, RN-11
- **Valida:** CA-13
- **Decisões base:** ADR-005
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T013 e T040. O Core só emite esquerda e direita. O `CallPhrases`, no Runtime, troca as frases por "por dentro" e "por fora" conforme o lado configurado, e o modo oval usa a espera do livre de 500 ms.

**Critério de aceite (testável):**
- Com o modo oval ligado e o lado de dentro à esquerda, `car_left` resolve para `spotter.car_inside`.
- A espera do livre passa para 500 ms.

**Testes a escrever:**
- *Unit:* mapeamento de aviso para frase no modo oval, em `Runtime.Tests` (CA-13).

---

#### T-07 — Benchmark do motor e guarda de zero alocação

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-02
- **Implementa:** RN-34
- **Valida:** CA-31
- **Decisões base:** ADR-002
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T018. O `engine.Update` com 64 carros leva de 0,53 a 0,61 µs, com 0 B alocados por frame.

**Critério de aceite (testável):**
- O teste `Update_nao_aloca_memoria` está verde na CI.

**Testes a escrever:**
- *Unit:* `Update_nao_aloca_memoria`.
- *Benchmark:* `SpotterEngineBenchmarks`.

---

### Fase 3: Telemetria

**Objetivo da fase:** conectar sozinho em cada jogo e entregar frames normalizados.

**Critério de conclusão da fase:** os quatro jogos conectam e passam no roteiro manual (CA-19 em cada um).

---

#### T-08 — Fatia de detecção do jogo, conexão e gravação

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-01
- **Implementa:** RN-20, RN-21
- **Valida:** CA-22
- **Decisões base:** ADR-003
- **Telas:** UI-03 (default, disponivel, emBreve)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T020 e T021. O que a fatia cobre:
- o `ITelemetrySource`, o `GameDetector` e o `TelemetrySources`;
- a tentativa de conexão a 1 Hz só nos jogos habilitados;
- o formato `.rsrec` e o `rsrecorder` (`record`, `replay`).

**Critério de aceite (testável):**
- Um jogo desabilitado não conecta.
- Uma gravação reproduzida pelo motor gera os mesmos avisos.

**Testes a escrever:**
- *Unit:* `RecordingAndDetectionTests` (CA-22).

---

#### T-09 — Fatia do adaptador do Le Mans Ultimate

- **Status:** Concluído
- **Complexidade:** Alta
- **Depende de:** T-08
- **Implementa:** RN-07, RN-08, RN-10, RN-20
- **Valida:** CA-19
- **Decisões base:** ADR-003
- **Portas de mão única:** nenhuma; o layout segue a licença dos headers da Studio 397

**Descrição:**
Origem: T024 e T061 (LMU). O que a fatia cobre:
- a leitura do `LMU_Data`, com a trava e os eventos do SDK;
- o rumo convertido a partir do `mOri`;
- o pit casado pelo id;
- o status da sessão.

Foi aprovado no jogo em 2026-12-01: LMU 1.4.2, Portimão, 38 carros, cerca de 51 Hz, e os 18 itens do roteiro manual. Detalhes em `docs/telemetry/lmu.md`.

**Critério de aceite (testável):**
- Os testes de layout batem com os offsets dos headers.
- O roteiro manual do LMU está aprovado.

**Testes a escrever:**
- *Unit:* `LmuLayoutTests` e `LmuMapperTests`.
- *Manual:* `docs/testes/manual.md`, itens 1 a 18 (CA-19).

---

#### T-10 — Fatia do adaptador do Automobilista 2

- **Status:** Bloqueado
- **Bloqueio:** falta a fonte oficial do layout (header de shared memory da Reiza), e o jogo não está instalado
- **Complexidade:** Alta
- **Depende de:** T-08
- **Implementa:** RN-07, RN-08, RN-20
- **Valida:** CA-19
- **Decisões base:** ADR-003
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T022. O que a fatia cobre:
- o `$pcars2$`, com a consistência por `mSequenceNumber`;
- a posição, o rumo e a velocidade;
- o pit e o replay.

Documentar em `docs/telemetry/ams2.md`.

**Critério de aceite (testável):**
- Os testes de layout e do mapeamento estão verdes.
- O roteiro manual do AMS2 está aprovado.

**Testes a escrever:**
- *Unit:* testes de layout e de mapeamento do AMS2.
- *Manual:* roteiro de 18 itens (CA-19).

---

#### T-11 — Fatia do adaptador do ACC

- **Status:** Bloqueado
- **Bloqueio:** falta a fonte oficial do layout (documentação de shared memory da Kunos)
- **Complexidade:** Alta
- **Depende de:** T-08
- **Implementa:** RN-07, RN-08, RN-20
- **Valida:** CA-19
- **Decisões base:** ADR-003
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T023. O que a fatia cobre:
- os três mapeamentos `acpmf_*`, com o `packetId`;
- os ids dos carros;
- o pit do jogador e dos rivais.

Documentar em `docs/telemetry/acc.md`.

**Critério de aceite (testável):**
- Os testes de layout e do mapeamento estão verdes.
- O roteiro manual do ACC está aprovado.

**Testes a escrever:**
- *Unit:* testes de layout e de mapeamento do ACC.
- *Manual:* roteiro de 18 itens (CA-19).

---

#### T-12 — Fatia do adaptador do iRacing, com indicação de lado nativa

- **Status:** Bloqueado
- **Bloqueio:** falta a fonte oficial do layout (iRacing SDK)
- **Complexidade:** Alta
- **Depende de:** T-08
- **Implementa:** RN-12, RN-20, RN-31
- **Valida:** CA-25, CA-19
- **Decisões base:** ADR-003, ADR-008
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T025 e T014. O motor já aceita o `SideHint` (T014). Falta o adaptador:
- o header do irsdk, o buffer triplo e o evento;
- o `CarLeftRight`.

**Critério de aceite (testável):**
- A indicação de lado do jogo gera os mesmos avisos.
- O roteiro manual do iRacing está aprovado.

**Testes a escrever:**
- *Unit:* mapeamento do `CarLeftRight` para o `SideHint` (CA-25).
- *Manual:* roteiro de 18 itens (CA-19).

---

#### T-13 — Fatia de validação de layout ao conectar

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-09
- **Implementa:** RN-23
- **Valida:** CA-21
- **Decisões base:** ADR-003
- **Telas:** UI-01 (layoutIncompativel), UI-02 (layoutIncompativel)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T026. Conferir o layout conforme a RN-23: tamanho no `TryConnect` e, no LMU (que não publica versão de layout), as invariantes do SDK por vários frames seguidos no `Read`. Se não baterem, não ler os dados e mostrar o aviso de versão incompatível no Painel e no tray.

**Critério de aceite (testável):**
- Um mapeamento de tamanho diferente não conecta e mostra o aviso.
- Invariantes quebradas por vários frames seguidos viram layout incompatível e mostram o aviso; frames ruins isolados, não.

**Testes a escrever:**
- *Unit:* `TryConnect` e `Read` com memória sintética de tamanho errado e com invariantes quebradas (CA-21).
- *Unit:* loop de telemetria com fonte falsa: o aviso acende, adia a nova tentativa e some (CA-21).

---

#### T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-09
- **Implementa:** RN-22, RN-31
- **Valida:** CA-20
- **Decisões base:** ADR-002, ADR-003
- **Telas:** UI-01 (aguardandoSessao), UI-02 (aguardandoSessao)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: backlog (achados do teste da 0.1.0).
- **Status no menu:** com o jogo no menu, o Painel e o tray mostram "Jogo aberto, aguardando sessão" em vez de "Conectado" a 0 Hz.
- **Eventos do LMU:** os `LMU_Data_*` não existem no menu. Quando surgirem, o adaptador passa a usá-los, saindo do polling de 10 ms.

**Critério de aceite (testável):**
- Com a memória zerada, o status é "aguardando sessão".
- Os eventos são abertos quando aparecem, sem reconectar.

**Testes a escrever:**
- *Unit:* status com a memória do menu e reabertura dos eventos, com eventos nomeados criados no teste (CA-20).
- *Manual:* abrir o RaceSpotter com o LMU no menu e entrar na pista.

---

#### T-15 — Benchmark de leitura por jogo

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-09
- **Implementa:** RN-34
- **Valida:** CA-31
- **Decisões base:** ADR-002
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T027. No LMU, o `Map` com 60 carros leva cerca de 0,56 µs e aloca 0 B, e o benchmark já existe. Falta:
- uma guarda na CI de 0 B no `Read`;
- repetir o benchmark para cada adaptador novo.

**Critério de aceite (testável):**
- Um teste falha se o `Read` ou o `Map` de algum adaptador alocar memória.

**Testes a escrever:**
- *Unit:* `Read_nao_aloca_memoria` por adaptador.
- *Benchmark:* `LmuMapperBenchmarks`.

---

### Fase 4: Áudio

**Objetivo da fase:** tocar a frase certa, com rádio, em menos de 30 ms.

**Critério de conclusão da fase:** o audioprobe mede p99 ≤ 30 ms, e o aviso interrompe a fala atual.

---

#### T-16 — Fatia de saída WASAPI, fila sem trava e mixer com interrupção

- **Status:** Concluído
- **Complexidade:** Alta
- **Depende de:** T-01
- **Implementa:** RN-16, RN-30
- **Valida:** CA-17
- **Decisões base:** ADR-002, ADR-004
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T030, T031, T032 e T035. O que a fatia cobre:
- o spike S-01 (detalhe em `docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md`);
- a `SpscQueue`;
- a thread de render com MMCSS;
- o mixer de voz única, com interrupção por prioridade e fade de 3 ms;
- o `audioprobe`, que mediu p99 de cerca de 24,5 ms.

**Critério de aceite (testável):**
- O aviso do spotter corta o teste de voz.
- O audioprobe mede p99 ≤ 30 ms.

**Testes a escrever:**
- *Unit:* `VoiceMixerTests` (CA-17).
- *Medição:* `audioprobe`.

---

#### T-17 — Fatia de pacotes de voz: carga, reserva e variação

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-16
- **Implementa:** RN-13, RN-14, RN-15
- **Valida:** CA-14, CA-15, CA-16
- **Decisões base:** ADR-005
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T033. O que a fatia cobre:
- o `.rspack` (zip ou pasta), com o `pack.json` lido por JSON source-gen;
- os clipes `.rsop`, decodificados com o Concentus e convertidos para a taxa do dispositivo;
- a `PhraseTable`, com as reservas resolvidas ao carregar e o sorteio sem repetir.

**Critério de aceite (testável):**
- Uma chave ausente usa a reserva.
- Um pacote inválido é rejeitado.
- Duas falas seguidas usam variações diferentes.

**Testes a escrever:**
- *Unit:* `VoicePackTests` (CA-14, CA-15, CA-16).

---

#### T-18 — Fatia do efeito de rádio e dos bipes

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-16
- **Implementa:** RN-17
- **Valida:** CA-28
- **Decisões base:** ADR-005
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T034. O efeito usa:
- biquad de 300 a 3400 Hz;
- compressor;
- soft clip;
- chiado;
- bipes de abertura e de fechamento.

O aviso não espera o bipe.

**Critério de aceite (testável):**
- O sinal processado fica limitado à banda.
- O aviso começa sem esperar o bipe.

**Testes a escrever:**
- *Unit:* `CatalogAndProcessingTests` (CA-28).

---

#### T-19 — Fatia de escolha do dispositivo de saída

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-16
- **Implementa:** RN-29
- **Valida:** CA-30
- **Decisões base:** ADR-004, ADR-006
- **Telas:** UI-06 (dispositivo, dispositivoRemovido)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T051 (pendente) e o backlog. O que a fatia cobre:
- listar os dispositivos de saída na página Áudio e rádio;
- guardar o id do dispositivo no `settings.json`;
- reabrir a WASAPI no dispositivo escolhido, voltando ao padrão do Windows se ele sumir.

**Critério de aceite (testável):**
- O aviso sai no dispositivo escolhido.
- Um dispositivo removido volta ao padrão sem travar.

**Testes a escrever:**
- *Unit:* escolha do dispositivo e volta ao padrão, com um enumerador falso (CA-30).
- *Manual:* headset diferente do padrão.

---

### Fase 5: Voz e catálogo

**Objetivo da fase:** frases pt-BR e en completas, geradas e validadas pelo PackTool.

**Critério de conclusão da fase:** os pacotes oficiais cobrem 100% das chaves.

---

#### T-20 — Fatia do catálogo de frases e do PackTool

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-17
- **Implementa:** RN-13, RN-18
- **Valida:** CA-18
- **Decisões base:** ADR-005
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T040, T041, T042 e T045. O que a fatia cobre:
- o `catalog/spotter.json`, com 18 chaves em pt-BR e en, embutido no app;
- o PackTool, com os comandos `script`, `validate`, `build` (normalização a −16 LUFS), `tts` (Piper externo) e `ouvir`;
- o guia de gravação humana.

**Critério de aceite (testável):**
- O `packtool validate` lista as chaves ausentes de um pacote incompleto.

**Testes a escrever:**
- *Unit:* `CatalogAndProcessingTests` (catálogo e validação).

---

#### T-21 — Pacotes oficiais Faber (pt-BR) e Joe (en)

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-20
- **Implementa:** RN-19
- **Valida:** CA-18
- **Decisões base:** ADR-005
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T043 e T044.
- **Licenças:** conferidas. Faber e Joe são CC0, e o Ryan foi descartado por ser CC BY-NC-SA.
- **Pacotes gerados:** `ptbr-piper-faber`, com 148 KB, e `en-piper-joe`, com 135 KB, os dois com 100% de cobertura.
- **Voz e frases:** a voz Faber foi aprovada pelo usuário, com as frases no tom do rádio brasileiro.

**Critério de aceite (testável):**
- O `packtool validate` mostra 100% de cobertura nos dois pacotes.

**Testes a escrever:**
- *Unit:* cobertura dos pacotes oficiais contra o catálogo (CA-18).

---

### Fase 6: Interface e operação

**Objetivo da fase:** um app de tray completo, configurável e localizado.

**Critério de conclusão da fase:** o tray e as cinco páginas da janela funcionam, e as configurações persistem.

---

#### T-22 — Fatia do pipeline em tempo real e do tray

- **Status:** Concluído
- **Complexidade:** Alta
- **Depende de:** T-09, T-17
- **Implementa:** RN-16, RN-24
- **Valida:** CA-23
- **Decisões base:** ADR-002, ADR-006
- **Telas:** UI-01 (aguardando, conectado, silenciado, desligado), UI-02 (aguardando, conectado, radar, silenciado, semPacote, erroAudio, semHistorico)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T050 e T054. O que a fatia cobre:
- o `SpotterService`: detecção a 1 Hz, thread de telemetria, motor, frase resolvida antes, mixer e saída, pacotes carregados em segundo plano e histórico para a UI;
- o tray: status, ligar e desligar com aviso falado, testar voz, silenciar por 10 minutos, configurações e sair.

**Critério de aceite (testável):**
- Com o spotter desligado, nenhum aviso é falado.
- Com o silêncio ativo, o tray mostra o horário de fim.

**Testes a escrever:**
- *Unit:* `RuntimeTests` (CA-23).
- *Manual:* roteiro, itens 13 a 15.

---

#### T-23 — Fatia da janela de configurações e da persistência

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-22
- **Implementa:** RN-25
- **Valida:** CA-24
- **Decisões base:** ADR-006
- **Telas:** UI-04 (default, restaurado), UI-06 (default)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T051 e T052 (a parte global). O que a fatia cobre:
- as páginas Painel (com radar), Jogos, Spotter, Voz e idioma e Áudio e rádio, montadas em código;
- o `settings.json` com gravação atômica 600 ms depois da última mudança;
- as mudanças valendo na hora;
- um arquivo inválido virando o padrão.

**Critério de aceite (testável):**
- Mudar o intervalo de "Segura!" vale sem reiniciar e persiste.
- Um arquivo corrompido abre com os padrões.

**Testes a escrever:**
- *Unit:* `SettingsStore` com arquivo ausente ou inválido e conversão para `SpotterOptions` (CA-24).

---

#### T-24 — Fatia da interface em pt-BR e en

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-22
- **Implementa:** RN-27
- **Valida:** CA-26
- **Decisões base:** ADR-006
- **Telas:** UI-05 (default, semPacotes)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T053. Textos da UI em pt-BR e en, com troca em tempo real e teste de paridade de chaves.

**Critério de aceite (testável):**
- Todas as chaves existem nos dois idiomas.
- A troca vale sem reiniciar.

**Testes a escrever:**
- *Unit:* paridade de chaves entre pt-BR e en (CA-26).

---

#### T-25 — Fatia de perfis de configuração por jogo

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-23
- **Implementa:** RN-26, RN-10
- **Valida:** CA-29
- **Decisões base:** ADR-006
- **Telas:** UI-04 (perfil)
- **Portas de mão única:** schema: formato do `settings.json`, que precisa migrar o arquivo da 0.1.0

**Descrição:**
Origem: T052 (perfis). O que a fatia cobre:
- guardar as configurações do spotter por `GameId`;
- aplicar o perfil do jogo conectado;
- migrar o `settings.json` atual (`Format: 1`) para o formato com perfis, sem perder nada.

**Critério de aceite (testável):**
- Ao conectar no LMU e depois no ACC, o motor usa as dimensões de cada perfil.
- O arquivo da 0.1.0 é migrado sem perda.

**Testes a escrever:**
- *Unit:* migração do `Format 1` e escolha do perfil por jogo (CA-29).

**Riscos / pontos de atenção:**
- A questão em aberto da seção 9 (perfil automático ou manual) muda a interface desta tarefa.

---

### Fase 7: Validação e release

**Objetivo da fase:** distribuir, atualizar, assinar e comprovar o desempenho.

**Critério de conclusão da fase:** release assinada, atualização funcionando e metas de desempenho medidas.

---

#### T-26 — Fatia de empacotamento, atualização e release 0.1.0

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** T-22
- **Implementa:** RN-28, RN-35, RN-36
- **Valida:** CA-27
- **Decisões base:** ADR-007
- **Telas:** UI-01 (atualizacao)
- **Portas de mão única:** contrato público: feed de atualização no GitHub Releases e id do app no Velopack

**Descrição:**
Origem: T062, T063 e T065. O que a fatia cobre:
- o Velopack (`Setup.exe`, zip portátil e feed);
- o `VelopackApp.Build().Run()`;
- a checagem de atualização no tray;
- o `release.yml` disparado pela tag;
- a release `v0.1.0`, publicada em 2026-12-01.

**Critério de aceite (testável):**
- O `Setup.exe` da release instala sem admin.
- O tray oferece a versão nova quando existe uma.

**Testes a escrever:**
- *Manual:* instalar a release e checar a atualização, com e sem internet (CA-27).

---

#### T-27 — Corrigir a versão dos builds da CI para ficar abaixo das releases

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-26
- **Implementa:** RN-28
- **Valida:** CA-27
- **Decisões base:** ADR-007
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: backlog. Hoje a CI gera a versão `0.1.<run_number>` (ex.: 0.1.21), acima das releases. Quem instalou um build da CI não recebe a 0.1.1. A correção é usar uma versão de pré-release abaixo da próxima release, por exemplo `0.1.1-ci.<run_number>`.

**Critério de aceite (testável):**
- A versão do build da CI é sempre menor que a da próxima tag pela ordem SemVer.
- Um build da CI instalado recebe a release seguinte.

**Testes a escrever:**
- *Manual:* instalar um build da CI e checar a atualização para a release.

---

#### T-28 — Assinatura de código pela SignPath Foundation

- **Status:** Bloqueado
- **Bloqueio:** inscrição na SignPath Foundation enviada em 03/12/2026; falta a aprovação. Depois dela, o mantenedor faz a configuração na SignPath e no GitHub (passos abaixo) e lança a primeira release assinada. O código passou na review (REVIEW-T-28-2026-12-03-round5)
- **Complexidade:** Média
- **Depende de:** T-26
- **Implementa:** RN-36
- **Valida:** CA-32
- **Decisões base:** ADR-007
- **Portas de mão única:** configuração de permissão — secret `SIGNPATH_API_TOKEN`, variável `SIGNPATH_ORGANIZATION_ID` e certificado da SignPath no `release.yml`

**Descrição:**
Origem: T064. O Smart App Control confere cada executável que roda, não só o instalador. Além do `RaceSpotter.exe`, o vpk monta binários próprios: o `Update.exe` (com o ícone do app), que aplica as atualizações, e o lançador do zip portátil. Sem assinatura neles, o app instala mas não atualiza. As DLLs de terceiros (Skia, HarfBuzz, ANGLE) já vêm assinadas pela Microsoft e pela Avalonia, e o vpk não as reassina.

Como a SignPath só assina artefatos do GitHub Actions, com aprovação manual a cada pedido, o `release.yml` faz dois pedidos por release:
1. **1ª passada do vpk** (`vpk-sign.ps1 -Mode collect`): junta os binários que o vpk assinaria, por hash, e manda para a SignPath (configuração `binarios`).
2. **2ª passada do vpk** (`-Mode apply`): o vpk gera os mesmos binários, e cada um é trocado pela cópia assinada antes de entrar no pacote, no zip e no Setup.exe. Se algum não bater pelo hash, a release falha.
3. **Setup.exe:** ele embute o pacote, então vai num segundo pedido depois do `vpk pack` (configuração `setup`).
4. **Conferência** (`vpk-verify.ps1`): todos os executáveis do Setup.exe, do zip e do pacote precisam estar com assinatura válida, ou a release não é publicada.

A CI ensaia as duas passadas sem a SignPath (`-DryRun`), provando a cada build que o vpk gera os mesmos binários.

Sem a variável `SIGNPATH_ORGANIZATION_ID` e o secret `SIGNPATH_API_TOKEN`, a release sai sem assinatura, com aviso. Com só um dos dois, ela falha.

**Configuração depois da aprovação (mantenedor):**
- Na SignPath: projeto `RaceSpotter`, política `release-signing`, o GitHub como Trusted Build System e as configurações de artefato `binarios` e `setup` (arquivos em `.github/signpath/`).
- No GitHub: instalar o app da SignPath no repositório, criar a variável `SIGNPATH_ORGANIZATION_ID` e o secret `SIGNPATH_API_TOKEN`.

**Critério de aceite (testável):**
- O `Get-AuthenticodeSignature` mostra `Valid` em todos os executáveis do Setup.exe, do zip portátil e do pacote (`vpk-verify.ps1` no `release.yml`).
- A CI prova, a cada build, que as duas passadas do vpk geram os mesmos binários.
- O Smart App Control não bloqueia a instalação.

**Testes a escrever:**
- *Script:* `vpk-sign.ps1 -SelfTest` (coleta por hash, troca pela cópia, falha sem cópia ou sem assinatura, Setup.exe fora; pelo ponto de entrada, com e sem `-DryRun` e falha sem arquivos).
- *Script:* `vpk-verify.ps1 -SelfTest` (Setup.exe, zip e só o pacote desta versão; `.exe` e `.dll`; falha com PE sem assinatura ou alterado; `-ReportOnly` não falha; falta de cada container falha).
- *Manual:* instalar a release num Windows 11 com o Smart App Control ligado (CA-32).

---

#### T-29 — Medir o desempenho e reduzir a memória depois de abrir a janela

- **Status:** Bloqueado
- **Bloqueio:** falta a medição com o jogo rodando na máquina de referência (roteiro em `docs/testes/desempenho.md`). O Controle Inteligente de Aplicativos dessa máquina não deixa instalar nem abrir o app sem assinatura, então a medição depende da T-28 (ou de outra máquina com o LMU). O código da liberação de memória e o script de medição já estão na branch `task/PLAN-001-T-29`
- **Complexidade:** Média
- **Depende de:** T-22
- **Implementa:** RN-30, RN-32, RN-33, RN-35
- **Valida:** CA-31
- **Decisões base:** ADR-002, ADR-006
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: T060 e o backlog. Medições até agora:
- 0,36% de CPU no tray;
- cerca de 137 MB com os pacotes, no build JIT;
- cerca de 265 MB, com 176 MB privados, depois de abrir a janela.

O que fazer:
- medir o build AOT com o jogo rodando;
- liberar a árvore visual e os recursos do Skia ao fechar a janela;
- registrar os resultados dos RNF na máquina de referência.

**Critério de aceite (testável):**
- Com o jogo rodando, o processo fica abaixo de 1% de CPU e de 150 MB, mesmo depois de abrir e fechar a janela.

**Testes a escrever:**
- *Medição:* roteiro com o Gerenciador de Tarefas e os contadores do processo, com os resultados registrados no plano ou num relatório (CA-31).

---

#### T-30 — Polimento das sugestões das reviews da T-19, T-25 e T-27

- **Status:** Concluído
- **Complexidade:** Baixa
- **Depende de:** T-19, T-25, T-27
- **Implementa:** RN-26, RN-29, RN-28
- **Valida:** CA-29, CA-30, CA-27
- **Decisões base:** ADR-006, ADR-007
- **Telas:** UI-04 (perfil), UI-06 (dispositivoRemovido)
- **Portas de mão única:** nenhuma

**Descrição:**
Origem: sugestões das reviews (`REVIEW-T-19-*`, `REVIEW-T-25-*`, `REVIEW-T-27-*`). O que a fatia cobre:
- no seletor de perfil da página Spotter, marcar os jogos que ainda não têm adaptador ("em breve");
- atualizar a página aberta quando o jogo conectado muda (dica "Este é o jogo conectado") e quando o dispositivo de saída escolhido some ou volta (aviso de UI-06.dispositivoRemovido);
- na versão dos builds da CI, aceitar como base só tags no formato `vX.Y.Z`.

**Critério de aceite (testável):**
- O seletor de perfil indica quais jogos ainda não estão disponíveis.
- Com a página Spotter ou Áudio e rádio aberta, a dica do jogo conectado e o aviso de dispositivo indisponível acompanham a mudança sem trocar de página.
- Uma tag fora do formato `vX.Y.Z` (ex.: `v2`, `v1.0.0+build`) não vira a base da versão da CI.

**Testes a escrever:**
- *Unit:* opções do seletor de perfil (disponível, conectado) e a decisão de remontar a página quando o estado muda.
- *Script:* casos novos no `-SelfTest` do `ci-version.ps1`.

---

## 6. Testes transversais

- [x] **Roteiro manual no LMU:** 18 itens aprovados em 2026-12-01.
- [ ] **Roteiro manual no AMS2, no ACC e no iRacing:** depende de T-10, T-11 e T-12.
- [ ] **Regressão por replay:** gravações `.rsrec` de sessões reais no `Core.Tests`, com a sequência de avisos esperada.

## 7. Rollback e contingência

- **Release com defeito:** publicar a versão anterior como release nova, com número maior, porque o Velopack só atualiza para frente. Os usuários podem usar o zip portátil de uma release anterior.
- **Migração do `settings.json` (T-25):** guardar uma cópia `settings.v1.json` antes de migrar. Se a leitura falhar, voltar ao arquivo antigo.

## 8. Pontos de validação humana

- [ ] Antes de toda tag `vX.Y.Z`: confirmação do mantenedor e roteiro manual do LMU aprovado.
- [ ] Depois de **T-14**: teste manual abrindo o RaceSpotter com o LMU no menu.
- [ ] Na primeira release depois de **T-27** (0.1.1): itens 23 e 24 do roteiro manual, atualizando um build da CI para a release.
- [ ] Depois de **T-19**: itens 19 a 22 do roteiro manual (`docs/testes/manual.md`), com um headset diferente do padrão do Windows.
- [x] Antes de **T-25**: responder à questão em aberto sobre o perfil automático ou manual (respondida: automático).
- [ ] Depois de **T-28**: conferir a assinatura dos binários antes de anunciar a release.
- [ ] Antes de começar **T-10**, **T-11** ou **T-12**: confirmar a fonte oficial do layout e a licença dela.

## 9. Questões em aberto

- [x] O perfil é escolhido sozinho pelo jogo conectado ou também pode ser escolhido à mão? — *responsável: Alexsir-Wolf* — *bloqueia: T-25*. **Resposta (2026-12-02):** automático. Cada jogo tem o próprio perfil, aplicado ao conectar; a página Spotter edita o perfil do jogo escolhido nela.
