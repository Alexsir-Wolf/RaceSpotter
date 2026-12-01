# Spec 001: RaceSpotter, spotter por voz para automobilismo virtual

- **Status:** rascunho para revisão
- **Data:** 2026-11-30

## 1. Objetivo

Criar um app desktop Windows de **spotter por voz**: avisa carros ao lado, três lado a lado e pista livre. As diretrizes são:

- **Muito performático:** latência mínima entre a telemetria e o som, e consumo de recursos desprezível com o jogo rodando.
- **Multilíngue desde o início,** com **pt-BR** como idioma principal.
- **Dois tipos de voz:** pacotes gravados por humanos e pacotes de **TTS neural pré-gerado**.

**Fora de escopo no MVP:**
- engenheiro de corrida (combustível, pneus, tempos), reconhecimento de voz e overlay;
- jogos além dos quatro listados;
- macOS e Linux.

## 2. Jogos do MVP

| Jogo | Fonte de dados | Observação |
|---|---|---|
| Automobilista 2 | MMF `$pcars2$` | sem plugin |
| Assetto Corsa Competizione | MMF `Local\acpmf_physics`, `_graphics`, `_static` | sem plugin |
| iRacing | MMF `Local\IRSDKMemMapFileName` + evento `Local\IRSDKDataValidEvent` | usa o `CarLeftRight` nativo |
| Le Mans Ultimate | MMF `LMU_Data` + lock `LMU_SharedMemoryLock*` | sem plugin |

## 3. Requisitos funcionais

### Spotter

- **RF-01:** detectar a sobreposição lateral de cada rival relativa ao jogador, com estes estados: livre, carro à esquerda, carro à direita, três lado a lado (no meio), três lado a lado à esquerda e três lado a lado à direita.
- **RF-02:** anunciar estes eventos:
  - `car_left`, `car_right`, `in_the_middle`, `three_wide_left`, `three_wide_right`, `still_there`, `clear_left`, `clear_right`, `clear_all_round`;
  - no modo oval, `car_inside`, `car_outside`, `clear_inside` e `clear_outside`.
- **RF-03:** um "livre" só é anunciado se a sobreposição daquele lado tiver sido anunciada antes.
- **RF-04:** repetir `still_there` em intervalo configurável (padrão de 3 s) enquanto houver sobreposição.
- **RF-05:** silenciar o spotter nestas situações:
  - jogador no pit lane, em replay ou observando outro carro;
  - velocidade do jogador abaixo do limite (padrão de 10 m/s);
  - volta de formação, quando o jogo informar.
- **RF-06:** desconsiderar rivais no pit lane.
- **RF-07:** obter as dimensões do carro do jogo quando o jogo as fornecer; caso contrário, usar o padrão por jogo ou por classe, configurável.
- **RF-08:** requisitos de robustez da detecção:
  - indexar o estado de cada rival pelo id do carro, e não pela posição na lista;
  - implementar o atraso de confirmação de sobreposição (`overlap_confirm_ms`);
  - considerar o heading do rival quando disponível;
  - manter o pipeline vivo quando houver exceção.

### Voz e idiomas

- **RF-10:** usar um **catálogo central de frases**: chave estável (ex.: `spotter.car_left`) → textos por idioma → clipes. O código só referencia chaves.
- **RF-11:** cada **pacote de voz** declara num manifesto:
  - idioma (BCP-47, ex.: `pt-BR`), tipo (`human` | `tts`), nome da voz e versão;
  - se o efeito de rádio já vem aplicado (`radio_prerendered: true|false`);
  - os clipes por chave, com variações sorteadas sem repetir a última.
- **RF-12:** ordem de fallback quando falta uma chave: mesmo pacote → outro pacote do mesmo idioma → pacote `en`. Cada fallback é registrado em log.
- **RF-13:** aplicar o **efeito de rádio em tempo real** (passa-faixa, compressão e saturação leve) nos pacotes com `radio_prerendered: false`, com bips de início e fim de transmissão configuráveis.
- **RF-14:** fornecer uma **ferramenta CLI de geração de pacote TTS**: lê o catálogo, chama um provedor de TTS neural, normaliza o volume e grava o pacote com o manifesto. O provedor é plugável; o primeiro é definido no plano.
- **RF-15:** validar o pacote ao carregar e listar as chaves ausentes por idioma.
- **RF-16:** a interface tem textos localizados (pt-BR e en no MVP) e troca de idioma sem reiniciar.

### Operação

- **RF-20:** detectar automaticamente o jogo em execução e conectar e desconectar sozinho.
- **RF-21:** permitir escolher o dispositivo de saída de áudio e ajustar volume e velocidade (taxa de fala, apenas no TTS).
- **RF-22:** carregar as configurações de um arquivo do usuário, com perfis por jogo.

## 4. Requisitos não funcionais (desempenho é critério de aceite)

| ID | Requisito | Meta |
|---|---|---|
| RNF-01 | Latência do frame de telemetria ao início do som (p99) | ≤ 30 ms, desconsiderando a latência do jogo |
| RNF-02 | Frequência do spotter | ≥ 60 Hz; no iRacing, acompanha o evento do SDK |
| RNF-03 | CPU com o jogo rodando (média) | < 1% de um núcleo |
| RNF-04 | Memória residente | < 150 MB com um pacote de voz carregado |
| RNF-05 | Alocação no caminho crítico (leitura → spotter → disparo) | zero alocações por tick, medido em benchmark |
| RNF-06 | Pausas de GC durante a sessão | nenhuma pausa > 1 ms atribuída ao caminho crítico |
| RNF-07 | Interrupção de fala | uma mensagem do spotter interrompe a atual em ≤ 10 ms |
| RNF-08 | Inicialização até ficar pronto | ≤ 1,5 s, sem contar o carregamento do pacote, que roda em segundo plano |
| RNF-09 | Distribuição | instalador único (`Setup.exe`), sem pedir admin e sem exigir runtime instalado, com atualização automática; também um zip portátil |

## 5. Critérios de aceite

- **CA-01:** dado um replay gravado de telemetria com uma sequência de ultrapassagem lado a lado, a sequência de eventos emitida bate com o gabarito. Há cenários próprios cobrindo aproximação por trás e pela frente, três lado a lado, fila indiana e saída para o pit.
- **CA-02:** um rival que troca de posição na lista de carros durante uma sobreposição não gera um falso "livre" nem uma repetição de "carro à esquerda".
- **CA-03:** os quatro jogos conectam automaticamente e emitem `car_left` e `car_right` em teste manual.
- **CA-04:** um pacote pt-BR humano e um pacote pt-BR TTS cobrem 100% das chaves do spotter; um pacote `en` serve de fallback.
- **CA-05:** os benchmarks (BenchmarkDotNet) comprovam RNF-01, RNF-03, RNF-05 e RNF-07 em máquina de referência.

## 6. Decisões em aberto (para o plano)

1. ~~Repositório~~ **Decidido:** `Alexsir-Wolf/RaceSpotter`, público, licença MIT.
2. ~~Interface~~ **Decidido:** Avalonia com NativeAOT (.NET 10 LTS). O núcleo roda independente da UI, e o app fica no tray durante a corrida com a janela descarregada.
3. ~~Provedor de TTS~~ **Decidido:** Piper (offline, grátis, com vozes pt-BR) como primeiro provedor. A interface fica plugável para Azure e ElevenLabs depois.
4. ~~Formato dos clipes~~ **Decidido:** Opus no pacote, decodificado para PCM na memória ao carregar.
