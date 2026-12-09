# Proposta Arquitetural: RaceSpotter

> Projeto open source (MIT) de Alexsir-Wolf · Documento gerado em 2026-12-01 · Versão 0.1 · Descreve a arquitetura da 0.1.0, já lançada

## 1. Sumário executivo

- **O que é:** um app para Windows que fica no tray e avisa por voz, em pt-BR, quando há um carro ao lado do piloto no simulador de corrida: "Carro na esquerda!", "Segura!", "Tá limpo!".
- **Por que esta arquitetura:** o aviso só tem valor se chegar antes do toque entre os carros e sem roubar desempenho do jogo. Por isso tudo é local, nativo e pré-calculado:
  - a telemetria é lida direto da memória que o jogo publica;
  - as frases já estão decodificadas na memória antes da corrida;
  - o caminho do dado até o som não aloca memória.
- **Resultado medido na 0.1.0:**
  - **Latência:** cerca de 24,5 ms do pedido até o som (p99), para uma meta de 30 ms.
  - **Motor do spotter:** cerca de 0,6 µs por frame com 64 carros.
  - **CPU:** 0,36% de um núcleo parado no tray.
  - **Teste real:** aprovado no Le Mans Ultimate com 38 carros, a cerca de 51 Hz.
- **Principais riscos:**
  - **Updates dos jogos mudam o layout da telemetria.** Mitigação: um adaptador isolado por jogo, gravação e replay de sessões, e atualização automática do app.
  - **Windows bloqueia o exe sem assinatura** (SmartScreen e Smart App Control). Mitigação: assinatura grátis pela SignPath Foundation.
- **Custo:** restrição de custo zero (ver seção 4). Esta proposta não estima esforço nem prazo.

---

## 2. Contexto e objetivos de negócio

### 2.1 Problema

Em simuladores de corrida, a visão lateral é ruim: monitor único, campo de visão estreito e retrovisor pequeno. O piloto vira para dentro da curva sem saber que há um carro ao lado, e o toque estraga a corrida dos dois. O spotter (o observador que avisa pelo rádio, como nas corridas reais) resolve isso. As soluções que existem falam inglês ou têm voz sintética de baixa qualidade, e não há nenhuma no tom do rádio de equipe brasileiro.

### 2.2 Objetivos de negócio

- Ser o spotter de referência para quem corre em pt-BR, com voz natural e frases no jeito brasileiro.
- **Desempenho invisível:** nenhuma queda de FPS perceptível e menos de 1% de CPU com o jogo rodando.
- Funcionar sem configuração: abrir o jogo e o spotter já estar ativo.
- Projeto aberto, que a comunidade possa auditar, traduzir e estender com novos pacotes de voz.

### 2.3 Não-objetivos

- Engenheiro de corrida completo (combustível, pneus, estratégia). As mensagens de corrida entram como evolução, na PRD-002.
- Reconhecimento de voz, overlay na tela ou integração com Discord ou streaming.
- macOS e Linux. Os jogos-alvo são Windows.
- Conta de usuário, servidor ou telemetria enviada para fora. O app é 100% local.
- TTS em tempo real. A voz é sempre pré-gerada.

### 2.4 Usuários e cargas esperadas

- **Usuários:** pilotos de simulador no PC, inicialmente a comunidade brasileira, na ordem de centenas a poucos milhares de instalações.
- **Carga:** cada instalação é isolada e roda na máquina do jogador. A carga é por máquina, não agregada:
  - até 128 carros por frame (o LMU já mostrou 38 na prática);
  - de 50 a 100 frames de telemetria por segundo;
  - um aviso de voz a cada poucos segundos nos momentos de disputa.

---

## 3. Atributos de qualidade prioritários

### 3.1 Latência (tempo de resposta do aviso)

- **Meta concreta:** do frame de telemetria ao início do som, p99 ≤ 30 ms (RNF-01); interrupção da fala atual por um aviso novo em ≤ 10 ms (RNF-07).
- **Por que é prioritário:** um carro a 200 km/h anda 1,7 m em 30 ms. Aviso atrasado é aviso inútil.
- **Como a arquitetura atende:**
  - thread de telemetria dedicada;
  - fila sem trava até a thread de áudio, com prioridade MMCSS;
  - WASAPI com buffer de 10 ms;
  - clipes já em PCM na memória (ADR-002 e ADR-004).

### 3.2 Eficiência de recursos (não atrapalhar o jogo)

- **Meta concreta:**
  - CPU média < 1% de um núcleo (RNF-03);
  - memória < 150 MB com um pacote carregado (RNF-04);
  - zero alocação por tick no caminho crítico (RNF-05);
  - nenhuma pausa de GC > 1 ms (RNF-06).
- **Por que é prioritário:** o jogo disputa CPU e GPU no limite. Um app que causa engasgo é desinstalado.
- **Como a arquitetura atende:**
  - NativeAOT;
  - structs e arrays pré-alocados;
  - GC em `SustainedLowLatency` durante a sessão;
  - janela descartada ao fechar, deixando só o tray.

### 3.3 Manutenibilidade e extensibilidade por jogo e por voz

- **Meta concreta:**
  - adicionar um jogo exige só um adaptador novo, sem tocar no motor;
  - adicionar uma voz ou idioma exige só um pacote `.rspack`, sem recompilar.
- **Por que é prioritário:** projeto de um mantenedor, com quatro jogos de layouts diferentes e uma comunidade que pode contribuir com vozes.
- **Como a arquitetura atende:**
  - `ITelemetrySource` por jogo, com o Core puro;
  - catálogo de frases por chave estável;
  - PackTool para gerar pacotes (ADR-003 e ADR-005).

### 3.4 Distribuição sem atrito

- **Meta concreta:** instalador único sem admin e sem runtime instalado, atualização automática e zip portátil (RNF-09).
- **Por que é prioritário:** público não técnico; quando um jogo muda o layout, a correção precisa chegar sozinha.
- **Como a arquitetura atende:** Velopack com releases públicas do GitHub (ADR-007).

Os demais atributos (segurança, disponibilidade, observabilidade) ficam no padrão da plataforma. Não há rede além da checagem de atualização, nem dado sensível, nem operação.

---

## 4. Restrições

| Categoria | Restrição | Origem |
|---|---|---|
| Plataforma | Windows 10/11 x64 | Os jogos-alvo só rodam no Windows |
| Fonte de dados | Só as interfaces de memória compartilhada que cada jogo publica, apenas para leitura | Os jogos não oferecem outra API em tempo real |
| Licença dos SDKs | Headers dos jogos não podem ser redistribuídos (ex.: os do LMU, da Studio 397). Os layouts são reimplementados em C# | Licença dos SDKs |
| Licença do projeto | MIT, repositório público `Alexsir-Wolf/RaceSpotter` | Decisão do mantenedor (2026-11-30) |
| Licença das vozes | Só vozes com licença que permita redistribuição (CC0). Vozes CC BY-NC-SA são descartadas | Licenças dos modelos de voz |
| Financeiro | Custo zero: sem servidor, sem serviço pago, assinatura de código pelo plano grátis da SignPath Foundation | Projeto pessoal e open source |
| Time | Um mantenedor, com experiência em .NET | Time atual |
| Stack | .NET (C#) | Domínio do mantenedor |
| Privacidade | Nada sai da máquina, exceto a checagem de atualização no GitHub | Política do projeto (README) |

---

## 5. Decisões arquiteturais (ADRs resumidos)

### ADR-001: Monolito modular em camadas, com núcleo de domínio puro

- **Contexto:** um único processo local, um mantenedor e quatro jogos e N vozes como pontos de variação (3.3).
- **Decisão:** uma solução .NET com projetos por responsabilidade:
  - `Core`: domínio puro, sem dependências;
  - `Telemetry`, `Audio` e `Localization`: dependem só do `Core`;
  - `Runtime`: compõe essas camadas;
  - `App`: interface, depende do `Runtime`.
  - As ferramentas (`PackTool`, `Recorder`, `AudioProbe`) reutilizam os mesmos projetos.
- **Justificativa:**
  - o motor do spotter testa sem jogo, sem áudio e sem UI;
  - cada ponto de variação fica isolado no seu projeto;
  - um processo só evita IPC no caminho crítico (3.1).
- **Alternativas consideradas:**
  - **Processo separado para o motor (serviço + UI):** descartado. IPC adicionaria latência e complexidade de instalação sem ganho para um app de uma máquina só.
  - **Projeto único:** descartado. Sem a regra de dependência, o Core acabaria acoplado ao Windows e à UI, e perderia os testes isolados.
- **Consequências:**
  - **Positivas:** testes rápidos do Core (cenários de geometria e replay) e ferramentas que compartilham o código de produção.
  - **Negativas:** a regra de dependência é garantida pelas referências dos projetos, não por um teste de arquitetura.

### ADR-002: Pipeline em tempo real com threads dedicadas e zero alocação

- **Contexto:** latência ≤ 30 ms e nenhuma pausa de GC no caminho crítico (3.1 e 3.2).
- **Decisão:** três threads com papéis fixos.
  - **Telemetria** (`AboveNormal`): espera o dado novo pelo evento do jogo, ou por polling de 10 ms; lê para um `TelemetryFrame` pré-alocado; roda o `SpotterEngine`; enfileira o aviso numa `SpscQueue` sem trava.
  - **Áudio** (MMCSS "Pro Audio"): consome a fila, faz a mixagem, o efeito de rádio e a saída WASAPI.
  - **UI:** lê um snapshot de estado a 4 Hz, só com a janela aberta.
- **Regras:**
  - no caminho crítico, usar `struct`, `Span<T>` e arrays pré-alocados, com no máximo 128 carros;
  - nunca usar LINQ, closures, `string` ou `async` no caminho crítico;
  - a frase de cada aviso é resolvida antes da sessão;
  - GC em `SustainedLowLatency` durante a sessão.
- **Justificativa:** a única forma de garantir RNF-05 e RNF-06 é não gerar lixo no tick. Threads dedicadas tiram o caminho crítico do ThreadPool e da UI.
- **Alternativas consideradas:**
  - **`async`/`Task` e Channels:** descartado, porque alocam e dependem do agendamento do ThreadPool.
  - **Tudo na thread de áudio:** descartado, porque a leitura da telemetria pode esperar trava e atrasaria o buffer de som.
- **Consequências:**
  - **Positivas:** 0 B por frame, garantido por teste na CI (`Update_nao_aloca_memoria`), e um `engine.Update` de cerca de 0,6 µs.
  - **Negativas:** código mais verboso e restrito. Contribuidores precisam conhecer as regras do caminho crítico.

### ADR-003: Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Contexto:** cada jogo publica a telemetria num formato próprio: AMS2 `$pcars2$`, ACC `acpmf_*`, iRacing irsdk e LMU `LMU_Data`. Cada um tem o seu protocolo de consistência: número de sequência, `packetId`, buffer triplo ou trava compartilhada.
- **Decisão:**
  - **Contrato:** a interface `ITelemetrySource` (`TryConnect`, esperar dado novo, `Read(ref TelemetryFrame)`), com um adaptador por jogo em `Telemetry/Games/<Jogo>`.
  - **Layouts:** reimplementados em C# a partir dos SDKs oficiais, com fonte e licença documentadas em `docs/telemetry/<jogo>.md`.
  - **Detecção:** o `GameDetector` tenta conectar a 1 Hz.
  - **Saída comum:** o adaptador normaliza tudo para `CarSample` (id, X/Z, rumo, velocidade, pit) e `FrameStatus` (fora de sessão, formação, replay). Sem nenhum frame, como no menu do jogo, o estado vem da própria fonte (`ITelemetrySource.IsAwaitingSession`).
- **Justificativa:**
  - é a única fonte de tempo real que os jogos oferecem (seção 4);
  - o adaptador isola o que muda com cada update do jogo (3.3);
  - normalizar no adaptador mantém o motor igual para todos os jogos.
- **Alternativas consideradas:**
  - **Plugins dentro do jogo:** descartado. Só alguns jogos aceitam plugins, e isso exigiria instalação no jogo.
  - **Biblioteca de terceiros por jogo:** descartado. A maioria não é compatível com AOT ou aloca memória a cada leitura.
- **Consequências:**
  - **Positivas:** o LMU conectou sem plugin e sem configuração.
  - **Negativas:** um update do jogo pode quebrar o layout. A validação de layout (RN-23) confere o tamanho e a versão do layout, quando o jogo a publica. O LMU não publica versão de layout, então o adaptador dele usa as invariantes documentadas no SDK (limites de contagem, índices e faixas). Uma mudança de layout que preserve todas as invariantes não é detectada. Os adaptadores do AMS2, do ACC e do iRacing estão bloqueados até haver a fonte oficial de cada layout.

### ADR-004: Saída de áudio WASAPI própria com COM gerado em compilação

- **Contexto:** o app é NativeAOT, com `BuiltInComInteropSupport=false`, e precisa interromper a fala em ≤ 10 ms sem alocar memória.
- **Decisão:** WASAPI em shared mode, orientado a evento, com `[GeneratedComInterface]`, uma thread de render própria e o formato de mixagem do dispositivo. O `IAudioClient3` é usado quando disponível. Detalhes em `docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md`.
- **Justificativa:** o NAudio usa interop COM clássico, que o AOT não suporta. Usaríamos só quatro interfaces COM dele.
- **Alternativas consideradas:**
  - **NAudio:** descartado pelo motivo acima.
  - **Modo exclusivo do WASAPI:** descartado, porque tomaria o dispositivo do jogo.
- **Consequências:**
  - **Positivas:** nenhuma dependência nativa no áudio; p99 de cerca de 24,5 ms do pedido até o som.
  - **Negativas:** o interop COM é mantido à mão. Sem troca automática de dispositivo: o `AudioOutputController` do Runtime abre a saída no dispositivo escolhido (RN-29), volta ao padrão do Windows se ele sumir e reabre nele quando ele volta, numa checagem a cada 2 s fora do caminho crítico (T-19).

### ADR-005: Voz pré-gerada em pacotes `.rspack`, decodificados para PCM ao carregar

- **Contexto:** a voz precisa soar natural, em vários idiomas, sem custo de CPU na corrida e sem depender de rede (3.1, 3.2 e seção 4).
- **Decisão:**
  - **Catálogo de frases:** `catalog/spotter.json`, com chave estável → textos por idioma; o código só usa a chave.
  - **Pacote de voz:** um `.rspack` (zip ou pasta) com o `pack.json` e os clipes Opus em `.rsop`.
  - **Decodificação:** feita com Concentus, em C# puro, em segundo plano, gerando PCM na taxa do dispositivo.
  - **Fallback de frase:** resolvido no carregamento, na ordem pacote → mesmo idioma → inglês.
  - **Efeito de rádio:** aplicado em tempo real, com passa-faixa de 300 a 3400 Hz, compressor e soft clip.
  - **TTS:** só no `PackTool`, com o Piper como processo externo. A voz padrão é a Faber (pt-BR, CC0).
- **Justificativa:** tocar um clipe é copiar amostras, o que tem custo quase zero. O TTS offline gera voz de boa qualidade sem custo e sem rede. O formato aberto deixa a comunidade gravar vozes humanas (`docs/voice-packs/gravacao.md`).
- **Alternativas consideradas:**
  - **TTS em tempo real (local ou nuvem):** descartado por latência, CPU, custo e dependência de rede.
  - **WAV no pacote:** descartado pelo tamanho. Com Opus, o pacote pt-BR fica em cerca de 148 KB.
  - **Efeito de rádio pré-aplicado:** fica como opção do pacote (`radioPrerendered`), não como regra.
- **Consequências:**
  - **Positivas:** pacotes pequenos e voz trocável sem recompilar.
  - **Negativas:** toda frase nova (por exemplo, os números da PRD-002) exige regerar os pacotes. Frases dinâmicas precisam ser montadas por concatenação de clipes.

### ADR-006: Interface Avalonia montada em código, tray primeiro

- **Contexto:** a UI precisa ser compatível com AOT e trimming, e não pode pesar durante a corrida (3.2).
- **Decisão:**
  - **Interface:** Avalonia 12, com a árvore visual montada em C#, sem XAML e sem bindings por reflexão.
  - **Tray como principal:** mostra o status e tem ligar/desligar, testar voz, silenciar por 10 minutos, abrir as configurações e sair.
  - **Janela de configurações:** Painel com radar ao vivo, Jogos, Spotter, Voz e idioma, Áudio e rádio. É descartada ao fechar.
  - **Configurações:** em `%APPDATA%\RaceSpotter\settings.json`, com JSON source-gen e gravação atômica 600 ms depois da última mudança. No formato 2 (T-25), as configurações do spotter ficam num perfil por jogo, aplicado quando o jogo conecta (RN-26); o arquivo da 0.1.0 (formato 1) é migrado ao carregar, com os valores dele virando o perfil do LMU.
  - **Textos da UI:** em pt-BR e en, com troca em tempo real.
- **Justificativa:** o XAML compilado e os bindings dependem de reflexão, o que quebra ou incha o build AOT. Durante a corrida, o usuário não olha a janela.
- **Alternativas consideradas:**
  - **WPF ou WinForms:** descartado pelo suporte fraco a NativeAOT e trimming.
  - **WebView ou Electron:** descartado pelo custo de memória e CPU.
- **Consequências:**
  - **Positivas:** um único exe AOT; a UI não interfere no spotter.
  - **Negativas:**
    - a interface em código é mais verbosa;
    - as DLLs nativas do Skia ficam ao lado do exe;
    - depois de abrir a janela, a memória sobe para cerca de 265 MB (T-29 do PLAN-001).

### ADR-007: Distribuição com Velopack e releases públicas do GitHub

- **Contexto:** o público não é técnico, e uma correção de layout precisa chegar rápido (3.4), com custo zero (seção 4).
- **Decisão:**
  - **Empacotamento:** Velopack gera o `Setup.exe` (sem admin), o zip portátil e o feed de atualização.
  - **Release:** a tag `vX.Y.Z` dispara o `release.yml`, que publica a release no GitHub.
  - **Atualização:** o app checa a release nova pelo tray. É a única conexão de rede do app.
  - **Assinatura Authenticode:** pela SignPath Foundation, a partir de uma 0.1.x (T064). Todos os executáveis que o vpk monta são assinados, inclusive o `Update.exe` e o lançador do zip portátil, em duas passadas do vpk (T-28).
- **Justificativa:** o Velopack aplica atualizações com deltas pequenos e funciona com o AOT. As releases públicas do GitHub não têm custo nem exigem servidor.
- **Alternativas consideradas:**
  - **MSIX ou Microsoft Store:** descartado, porque exige certificado e conta paga e restringe o acesso à memória de outros processos.
  - **Squirrel ou ClickOnce:** descartados. O Squirrel está sem manutenção, e o ClickOnce tem suporte limitado no .NET moderno e não funciona com AOT.
  - **Azure Trusted Signing para assinar:** descartado por ser pago.
- **Consequências:**
  - **Positivas:** instalação em um clique e atualização automática.
  - **Negativas:**
    - até a assinatura, o SmartScreen avisa e o Smart App Control bloqueia, o que está explicado no README;
    - o certificado da SignPath sai em nome da SignPath Foundation;
    - cada release faz dois pedidos de assinatura (binários e Setup.exe), e cada um espera a aprovação manual do mantenedor na SignPath;
    - a versão dos builds da CI é uma pré-release da próxima versão (`X.Y.(Z+1)-ci.<run_number>`, calculada por `.github/scripts/ci-version.ps1` a partir da última tag), abaixo da release seguinte pela ordem SemVer (T-27).

### ADR-008: Motor do spotter próprio, com estado por id do carro e máquina de estados por lado

- **Contexto:** listas de carros mudam de ordem entre frames, e avisos falsos ("livre" cedo, repetição) destroem a confiança no spotter (RF-01 a RF-08, CA-02).
- **Decisão:**
  - **Geometria:** alinhada pelo rumo do jogador.
  - **Estado de cada rival:** indexado pelo id do carro no jogo, com velocidade estimada por Δposição/Δt real.
  - **Máquina de estados por lado:** compara o que foi anunciado com o que é observado, com confirmação de sobreposição, atraso do "livre" e repetição de "Segura!" a cada 3 s, todos configuráveis.
  - **iRacing:** o lado informado pelo próprio jogo (`SideHint`) alimenta a mesma máquina de estados.
  - **Modo oval:** resolvido na camada de voz.
  - **Saída do motor:** devolve um `SpotterCall`, sem evento alocado.
- **Justificativa:** a robustez a reordenação e a ruído é o requisito central do produto. Um motor próprio, testado com cenários e replays `.rsrec`, dá controle total disso.
- **Alternativas consideradas:**
  - **Usar só o lado informado pelo jogo:** só o iRacing fornece esse dado.
  - **Estado indexado pela posição na lista:** descartado, porque gera falsos "livre" quando a lista reordena.
- **Consequências:**
  - **Positivas:** comportamento determinístico e testável por replay.
  - **Negativas:** as dimensões do carro não vêm do LMU, que usa o padrão de 4,5 × 1,8 m. Os ajustes por categoria ficam com o usuário.

### ADR-009: Mensagens de corrida na thread de telemetria, como falas de vários clipes no mixer

- **Contexto:** o PRD-002 acrescenta mensagens de corrida com números ("1 minuto, 32 e 4. Três décimos mais lento"). Elas não podem atrasar o spotter nem alocar no caminho da telemetria (RN-30, RN-34, ADR-002). A ADR-005 só cobre frase fixa: um clipe por aviso. Além disso, hoje o mixer guarda as falas normais numa fila e as toca depois de um aviso do spotter. Uma mensagem de vários clipes seguiria tocando pela metade depois da interrupção, contra a RN-42.
- **Decisão:**
  - **Dados de corrida:** o adaptador preenche, além do `TelemetryFrame`, um `RaceFrame` pré-alocado no Core. Ele traz a sessão (tipo, fase, bandeiras por setor, safety car, tempo restante, voltas máximas), o jogador (voltas, última e melhor volta, posição, combustível, energia, limitador, pit, bandeira do carro) e, por carro, posição, classe, tempo e voltas atrás do líder. A classe vira um id inteiro por sessão, sem `string`. Só é preenchido quando o scoring do jogo muda (no LMU, pelo tempo de scoring), não a cada frame.
  - **Detector de eventos (`RaceEventDetector`, no Core):** roda na thread de telemetria, **depois** de o spotter enfileirar o aviso do frame, e só quando o `RaceFrame` mudou. Compara com o estado anterior e escreve `RaceEvent` (struct) num buffer pré-alocado. Posição e gap na classe, média de consumo e debounce de um frame (RN-37) também ficam aqui. É código puro, testável por replay `.rsrec`, sem alocação.
  - **Agendador (`RaceMessageScheduler`, no Runtime, mesma thread):** aplica as chaves de configuração e as regras por sessão (RN-38, RN-41) e guarda as mensagens pendentes num array fixo, com prioridade, validade de 5 s e substituição por tipo (RN-42, RN-43). Só libera uma mensagem quando nenhum lado está anunciado no `SpotterEngine` e o mixer está sem fala normal tocando. Assim a fila de prioridades fica fora da thread de áudio.
  - **Fala de vários clipes no mixer:** o mixer ganha a fala composta (`Utterance`): até 16 clipes já decodificados, tocados em sequência, sem bipe entre eles. As falas vêm de um pool pré-alocado e passam pela `SpscQueue` como índice. Um aviso do spotter descarta a fala composta inteira, inclusive os clipes que faltavam, e também as falas compostas na fila. A fila das falas normais de um clipe (rádio ligado, teste de voz) não muda (RN-16).
  - **Leitor de números (no Localization):** um por idioma (pt-BR e en). Converte o valor numa sequência de **ids** de frase, escrita num `Span` do chamador, sem `string`. As chaves do catálogo viram ids inteiros ao carregar o pacote. Em pt-BR, os números de 0 a 99 são clipes inteiros ("trinta e dois", não "trinta" + "e" + "dois"), com a forma feminina dos terminados em 1 e 2 ("uma", "duas", "vinte e uma"). Também há clipes para 100 a 104 e para os conectores ("minuto", "minutos", "décimos", "P", "na classe", "mais lento"...). Em inglês, o mesmo esquema, sem gênero.
  - **Voz das mensagens de corrida:** resolvida ao carregar o pacote (como na ADR-005). Se o pacote escolhido cobre todas as chaves `race.*` e de números, ele é usado. Se falta qualquer uma, todas as mensagens de corrida usam a tabela do pacote oficial do mesmo idioma, carregado junto (RN-44). Nunca se misturam vozes numa mensagem.
  - **Configurações:** as chaves das categorias são lidas pela thread de telemetria num snapshot imutável trocado por `Volatile` quando o usuário muda algo, como já acontece com as opções do spotter.
- **Justificativa:**
  - Na thread de telemetria, o detector vê o mesmo frame e o mesmo estado do spotter sem cópia nem trava. Rodando só quando o scoring muda, o custo por frame é desprezível perto do `engine.Update` (0,6 µs).
  - A regra "não começa com carro ao lado" depende do estado do spotter, que só a thread de telemetria tem sem sincronização.
  - Encadear clipes já decodificados não copia amostras e mantém a interrupção em ≤ 10 ms (RN-30). O mixer só ganha a noção de "fala composta"; prioridade e validade ficam fora da thread de áudio.
  - Números de 0 a 99 inteiros soam melhor que número montado de dezena + "e" + unidade, e custam poucos clipes (~120 por idioma, cerca de 100 KB em Opus).
- **Alternativas consideradas:**
  - **Detector numa thread própria, com snapshot do scoring:** descartado. Exige copiar o scoring entre threads e sincronizar com o estado do spotter, só para tirar microssegundos de uma thread que tem folga.
  - **Montar o PCM da frase inteira num buffer e tocar como um clipe:** descartado. Copia centenas de KB por mensagem na thread de telemetria e exige um pool de buffers com dono compartilhado entre threads.
  - **Prioridade e validade dentro do mixer:** descartado. Leva regra de negócio para a thread de áudio, que tem o prazo mais apertado do app.
  - **Frases inteiras pré-geradas por valor** ("1 minuto, 32 e 4" como um clipe): inviável pela quantidade de combinações.
  - **Reserva por frase (RN-14) nas mensagens de corrida:** descartada pela RN-44, porque misturaria vozes no meio da frase.
- **Consequências:**
  - **Positivas:**
    - o caminho do spotter não muda, e o detector, o agendador e o leitor de números são testáveis sem jogo e sem áudio;
    - o `RaceFrame` é genérico, e os adaptadores do AMS2, do ACC e do iRacing só precisam preenchê-lo;
    - a guarda de alocação passa a cobrir também o detector e o agendador.
  - **Negativas:**
    - frase concatenada pode soar picotada; os clipes de números precisam ser gerados e normalizados com cuidado no PackTool, e conferidos de ouvido;
    - o pacote oficial do idioma fica carregado junto quando o pacote escolhido não cobre as chaves de corrida, o que aumenta a memória (a medir contra o RN-33);
    - o mixer fica mais complexo: a fala composta e o descarte na interrupção precisam de testes próprios.

### ADR-010: Montagem de pacotes no Audio, compartilhada pelo app e pelo PackTool, com MP3 por NLayer

- **Contexto:** o PRD-003 leva a montagem de pacotes para dentro do app: o usuário entrega WAV ou MP3, e o app normaliza, codifica e grava o `.rspack` (RN-60 a RN-64). Hoje o processamento (leitura de WAV, reamostragem, corte de silêncio, LUFS) é `internal` do PackTool, e só o codificador Opus está no Audio. O app passa a abrir pacotes de outras pessoas, então o carregamento precisa resistir a arquivo hostil (RN-69). E a montagem não pode atrasar o spotter (RN-62, RN-30).
- **Decisão:**
  - **Montagem no Audio (`RaceSpotter.Audio.Packs.Building`):** o `PackBuilder` recebe a pasta, as opções do pacote (nome, idioma, tipo, rádio, autor, licença, crédito) e o conjunto de chaves válidas, e devolve o relatório (cobertura e arquivos ignorados com o motivo). Leitura de WAV, reamostragem, corte de silêncio e LUFS saem do PackTool para cá, como estão. O PackTool passa a chamar o `PackBuilder`, e os dois geram o mesmo pacote. O Audio continua dependendo só do Core: as chaves válidas chegam como parâmetro, e quem compõe o catálogo é o Runtime.
  - **Um arquivo por vez:** cada áudio é decodificado, processado, codificado em Opus e gravado na entrada do zip antes do próximo. A memória fica em um clipe (até 15 s), não no pacote inteiro.
  - **MP3 com NLayer (MIT, C# puro, sem dependências):** decodifica para float. É código gerenciado, sem reflexão, compatível com NativeAOT.
  - **Execução:** uma `Thread` dedicada em `BelowNormal`, com `CancellationToken` e progresso por arquivo, criada pelo Runtime (`VoicePackManager`). Nunca usa a thread de telemetria nem a de áudio. Alocar é permitido, porque está fora do caminho crítico.
  - **Gravação atômica:** o pacote é escrito em `<id>.rspack.partial` na pasta do usuário e renomeado para `<id>.rspack` com `File.Move(overwrite)` ao terminar. O carregamento só enumera `*.rspack`, e o `.partial` é apagado no cancelamento, na falha e na próxima abertura do app.
  - **Manifesto continua no formato 1:** `author`, `license` e `credit` entram como campos opcionais. O `System.Text.Json` ignora campos desconhecidos, então um app antigo carrega um pacote novo sem os textos. Não há migração.
  - **Oficial ou de terceiro, pela pasta:** pacotes em `AppContext.BaseDirectory\packs` são oficiais; os de `%APPDATA%\RaceSpotter\packs` são de terceiros. Os ids dos oficiais ficam reservados. O id de um pacote montado é `user-` mais o nome em minúsculas, sem acento, com hífen no lugar de espaço.
  - **Gestão no Runtime (`VoicePackManager`):** instalar (valida antes de copiar), remover, montar, exportar roteiro e recarregar os pacotes sem reiniciar o app. A recarga reaproveita o carregamento em segundo plano que já existe e mantém o pacote escolhido, ou cai no oficial do idioma (RN-67).
  - **Carregamento defensivo (`VoicePack.Load`):** antes de ler qualquer clipe, valida o tamanho do `.rspack` (200 MB), o tamanho descompactado declarado de cada entrada (10 MB, conferido também durante a leitura) e os caminhos do manifesto (sem raiz, sem `..`, resolvidos dentro da pasta no pacote em pasta). Recusa um clipe acima de 15 s pelo total de amostras do cabeçalho, antes de alocar o buffer da decodificação. Os caminhos são todos validados antes de ler o primeiro clipe. Vale para todos os pacotes, oficiais e de terceiros.
  - **Roteiro (no Localization):** a geração do CSV sai do PackTool para o `PhraseCatalog`, que já conhece as chaves e os textos. O PackTool e o app usam a mesma função.
- **Justificativa:**
  - Uma só implementação da montagem evita que o pacote do app e o do PackTool divirjam em volume ou corte. O Audio já tem o Opus e o decodificador, então é o lugar natural.
  - O NLayer funciona igual em toda máquina. O decodificador do Windows (Media Foundation) não existe nas edições N sem o Media Feature Pack, exigiria COM novo e daria resultados diferentes na CI e no usuário.
  - Processar um arquivo por vez limita a memória de pico, o que importa porque a montagem pode rodar com o jogo aberto (RN-33).
  - Renomear no fim garante que o carregamento nunca veja um pacote pela metade.
  - Manter o formato 1 evita migração e deixa pacotes novos funcionarem em versões antigas.
- **Alternativas consideradas:**
  - **Media Foundation para MP3:** descartada pelas edições N do Windows e pelo COM a mais.
  - **Publicar o PackTool na release, sem montagem no app:** descartada pelo PRD-003. Continua exigindo linha de comando.
  - **Montagem num projeto novo (`RaceSpotter.Packs`):** descartada. Separaria o Opus e o decodificador do resto do áudio sem ganho de dependência.
  - **Manifesto no formato 2:** descartado. Os campos novos são opcionais e não mudam o significado dos antigos.
  - **Marcar o pacote como de terceiro no manifesto:** descartado. Qualquer um poderia declarar o próprio pacote como oficial. A pasta é decidida pelo instalador do app.
- **Consequências:**
  - **Positivas:**
    - o app e o PackTool geram pacotes iguais;
    - pacotes de terceiros funcionam em qualquer edição do Windows;
    - o carregamento fica protegido contra pacote hostil também para os oficiais.
  - **Negativas:**
    - o NLayer entra como dependência nova (licença no `THIRD-PARTY-NOTICES.md`) e aumenta o executável;
    - o código de processamento do PackTool muda de projeto e precisa de testes próprios no Audio, que hoje não existem;
    - a recarga de pacotes, que hoje só acontece quando a saída de áudio muda de taxa, passa a ser disparada pelo usuário. Ela troca a tabela de frases enquanto o spotter pode estar falando, e precisa de teste para isso.

---

## 6. Visão arquitetural

> **Níveis utilizados:** Context (1), Container (2) e Component (3) do processo principal. O sistema é um único processo, mas o pipeline em tempo real tem componentes cuja separação é a razão da arquitetura.

### 6.1 Contexto (C4, nível 1)

```mermaid
flowchart TB
    Piloto[Piloto de simulador]
    RS[RaceSpotter<br/>app desktop no tray]
    Jogos[Jogos de corrida<br/>LMU · AMS2 · ACC · iRacing]
    Win[Windows<br/>WASAPI · tray]
    GH[GitHub Releases<br/>Alexsir-Wolf/RaceSpotter]
    Criador[Criador de pacote de voz]

    Piloto -->|configura e ouve os avisos| RS
    Jogos -->|publicam telemetria em memória compartilhada| RS
    RS -->|toca a voz| Win
    RS -->|checa e baixa atualizações| GH
    Criador -->|gera .rspack com o PackTool| RS
```

O RaceSpotter nunca escreve nos dados do jogo. A única escrita é a trava de leitura que faz parte do protocolo do LMU. A única saída de rede é a checagem de atualização.

### 6.2 Containers (C4, nível 2)

```mermaid
flowchart TB
    subgraph PC[Máquina do piloto]
        App[RaceSpotter.exe<br/>.NET 10 NativeAOT + Avalonia]
        Settings[(settings.json<br/>%APPDATA%)]
        Packs[(Pacotes .rspack<br/>Opus)]
        MMF[[Memória compartilhada do jogo]]
    end
    subgraph Dev[Ferramentas de desenvolvimento]
        PackTool[PackTool<br/>CLI: script · tts · build · validate · ouvir]
        Recorder[rsrecorder<br/>CLI: record · replay]
        Probe[audioprobe<br/>medição de latência]
        Piper[piper.exe<br/>processo externo]
    end
    GH[GitHub Releases]

    MMF -->|leitura| App
    App --> Settings
    Packs -->|carregados em segundo plano| App
    PackTool -->|chama| Piper
    PackTool -->|gera| Packs
    Recorder -->|grava .rsrec da| MMF
    App -->|Velopack| GH
```

| Container | Responsabilidade | Tecnologia | Deploy |
|---|---|---|---|
| `RaceSpotter.exe` | Spotter em tempo real, tray e configurações | .NET 10 NativeAOT, Avalonia 12 | `Setup.exe` / zip do Velopack |
| Pacotes `.rspack` | Clipes de voz por idioma | Opus em `.rsop` + `pack.json` | Embutidos no instalador e nas releases |
| `settings.json` | Configuração do usuário | JSON source-gen, gravação atômica | Criado na primeira execução |
| `PackTool` | Gerar e validar pacotes de voz | CLI .NET + Piper externo | Só no repositório |
| `rsrecorder` | Gravar e reproduzir telemetria para testes | CLI .NET | Só no repositório |
| `audioprobe` | Medir a latência do áudio | CLI .NET AOT | Só no repositório / CI |

### 6.3 Componentes do `RaceSpotter.exe` (C4, nível 3)

```mermaid
flowchart LR
    subgraph App[RaceSpotter.App]
        Tray[Tray]
        Win[Janela de configurações<br/>Painel · Jogos · Spotter · Voz · Áudio]
        Upd[UpdateChecker<br/>Velopack]
    end
    subgraph Runtime[RaceSpotter.Runtime]
        Svc[SpotterService<br/>threads e ciclo de vida]
        Cfg[AppSettings]
        Phr[CallPhrases<br/>aviso → frase pré-resolvida]
    end
    subgraph Telemetry[RaceSpotter.Telemetry]
        Det[GameDetector]
        Src[ITelemetrySource<br/>Lmu · ...]
        Rec[Recording .rsrec]
    end
    subgraph Core[RaceSpotter.Core]
        Eng[SpotterEngine]
        Frame[TelemetryFrame · CarSample]
    end
    subgraph Audio[RaceSpotter.Audio]
        Q[SpscQueue]
        Mix[VoiceMixer]
        Fx[RadioEffect]
        Out[WasapiOutput]
        PackL[Packs: PhraseTable · Opus]
    end
    Loc[RaceSpotter.Localization<br/>catálogo e textos da UI]

    Tray --> Svc
    Win --> Svc
    Win --> Cfg
    Svc --> Det --> Src
    Src -->|preenche| Frame
    Svc --> Eng
    Eng -->|SpotterCall| Phr --> Q --> Mix --> Fx --> Out
    PackL --> Mix
    Loc --> PackL
    Loc --> Win
```

---

## 7. Fluxos críticos

### 7.1 Do frame de telemetria ao som

```mermaid
sequenceDiagram
    participant G as Jogo (LMU)
    participant T as Thread telemetria
    participant E as SpotterEngine
    participant Q as SpscQueue
    participant A as Thread áudio (MMCSS)
    participant W as WASAPI

    G->>G: publica frame e sinaliza LMU_Data_DataEvent
    T->>G: espera evento, pega a trava, copia para o TelemetryFrame
    T->>E: Update(in frame, now)
    E-->>T: SpotterCall (ex.: CarLeft)
    T->>Q: enfileira a frase pré-resolvida (sem alocar)
    A->>Q: consome no próximo período (≤ 10 ms)
    A->>A: interrompe a fala atual (fade 3 ms), mistura e aplica o rádio
    A->>W: escreve no buffer
    W-->>A: som em ~24,5 ms p99 desde o pedido
```

Nada nesse caminho aloca memória nem espera por I/O. A frase já é PCM na memória, e a fila é sem trava. Por isso o pior caso fica preso ao período do WASAPI.

### 7.2 Detecção e ciclo de vida da sessão

```mermaid
stateDiagram-v2
    [*] --> Aguardando
    Aguardando --> Conectado: TryConnect ok (tentativa a 1 Hz)
    Conectado --> EmSessao: frame com sessão ativa
    EmSessao --> Conectado: menu · replay · formação (silêncio)
    Conectado --> Aguardando: 5 s sem dado e jogo fechado
    EmSessao --> Aguardando: jogo fechado
```

No LMU, a memória existe no menu, mas fica zerada, e os eventos só surgem na sessão. Hoje, ao conectar no menu, a leitura cai para polling de 10 ms (achado no backlog).

---

## 8. Trade-offs assumidos

- **Latência × simplicidade de código:** priorizamos a latência. Isso pede threads dedicadas, zero alocação e interop COM próprio, e o código fica mais exigente para quem contribui.
- **Flexibilidade da voz × custo na corrida:** priorizamos o custo zero na corrida. A voz é pré-gerada, e frases dinâmicas exigem montar clipes.
- **Tamanho do binário × startup e independência:** priorizamos startup e independência com o AOT. São 40 MB no total com as DLLs do Skia, mas o app não exige runtime instalado.
- **Precisão das dimensões × configuração zero:** quando o jogo não publica as dimensões, usamos um padrão (4,5 × 1,8 m) e deixamos o ajuste com o usuário.
- **Cobertura de jogos × qualidade por jogo:** a 0.1.0 saiu só com o LMU validado no jogo real, em vez de quatro jogos sem teste.

---

## 9. Dívidas técnicas conscientes

- **Validação de layout do LMU por invariantes (T-13):**
  - **Limite:** o LMU não publica versão de layout. Uma mudança menor que o resto da página de 4 KB, que preserve as invariantes, passa sem aviso.
  - **Quando vira problema:** num update do LMU que mude campos no meio do layout sem alterar o tamanho.
  - **Como pagar:** conferir também a `gameVersion` contra as versões já validadas, se o jogo passar a publicar a versão do layout, e reforçar as invariantes.
- **Eventos do LMU não reabertos depois da conexão no menu:**
  - **Quando vira problema:** já acontece. O polling de 10 ms funciona, mas gasta CPU à toa e soma até 10 ms de latência.
  - **Como pagar:** reabrir os eventos quando eles surgirem.
- **Memória depois de abrir a janela (cerca de 265 MB):**
  - **Quando vira problema:** fere o RNF-04 se o usuário abrir a janela antes de correr.
  - **Como pagar:** liberar a árvore visual e os recursos do Skia ao fechar, e medir partindo só do tray.

---

## 10. Riscos e mitigações

| Risco | Impacto | Probabilidade | Mitigação |
|---|---|---|---|
| Update do jogo muda o layout da telemetria | Alto | Média | Adaptador isolado, validação de layout (RN-23), gravação `.rsrec` para reproduzir, atualização automática pelo Velopack |
| Falta da fonte oficial do layout do AMS2, do ACC ou do iRacing | Médio | Alta | Adaptadores bloqueados até haver a fonte; nada é inventado a partir de engenharia reversa |
| SmartScreen ou Smart App Control bloqueiam a instalação | Alto | Alta, até a assinatura | Aviso no README; assinatura pela SignPath Foundation |
| Aviso falso ou atrasado tira a confiança no spotter | Alto | Média | Testes de cenário e replay na CI, roteiro manual de 18 itens, tempos ajustáveis |
| Licença de voz ou de SDK violada | Alto | Baixa | Licenças conferidas (vozes CC0); headers dos jogos não são redistribuídos |

---

## 11. Próximos passos

1. **Pagar as dívidas da 0.1.1:** versão da CI, eventos do LMU, texto do Painel no menu e memória da janela.
2. **Assinar o código com a SignPath** (T064) e lançar a 0.1.1 assinada.
3. **Validação de layout nos adaptadores novos:** conferir a versão do layout no AMS2, no ACC e no iRacing, que a publicam (RN-23).
4. **Adaptadores do AMS2, do ACC e do iRacing,** quando as fontes oficiais estiverem disponíveis.
5. **PRD-002 (mensagens de corrida):** decidido na ADR-009, com SPEC-UI-002 e PLAN-002.
6. **PRD-003 (pacotes de voz de terceiros):** decidido na ADR-010, com SPEC-UI-003 e PLAN-003.

---

## 12. Apêndice: aspectos não cobertos

- **Requisitos funcionais detalhados e critérios de aceite:** ficam no PRD (`docs/prds/`).
- **Telas e estados da interface:** ficam na SPEC-UI (`docs/prototype/`).
- **Mapeamento dos campos de cada jogo:** fica em `docs/telemetry/<jogo>.md`.
- **Gravação de voz humana e licenças das vozes:** ficam em `docs/voice-packs/`.
- **Detalhe do ADR-004 (áudio):** fica em `docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md`.
- **Execução:** fica em `docs/plans/PLAN-001-spotter-por-voz.md`.
- **Cronograma e estimativa:** não se aplicam (projeto pessoal).
