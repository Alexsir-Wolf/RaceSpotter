# PRD: Spotter por voz

**Cliente/Produto:** RaceSpotter (open source, MIT)
**Autor:** Alexsir-Wolf
**Data:** 2026-12-01
**Status:** Em revisão

> Este PRD documenta a 0.1.x. A 0.1.0 foi lançada em 2026-12-01 só com o Le Mans Ultimate. Ele foi migrado em 2026-12-01 da spec 001 (RF, RNF e CA), que está no histórico do git. Os requisitos não funcionais daquela spec viraram as regras RN-30 a RN-36.

---

## 1. Visão geral

O RaceSpotter é um app de tray para Windows que lê a telemetria do simulador de corrida e avisa o piloto por voz, como o spotter de uma equipe pelo rádio:
- quando há um carro ao lado ("Carro na esquerda!");
- enquanto ele continua lá ("Segura!");
- quando o lado fica livre ("Limpo na esquerda!", "Tá limpo!").

A voz principal é pt-BR, pré-gerada e com efeito de rádio. O app conecta sozinho quando o jogo abre e não pode pesar no desempenho do jogo.

## 2. Problema e contexto

**Problema:** no simulador, o piloto não vê bem o que está ao lado: monitor único, campo de visão estreito e retrovisor pequeno. Ele fecha a porta num carro que não viu, e o toque estraga a corrida dos dois.

**Contexto atual:**
- Alguns jogos têm spotter próprio, mas em inglês e com voz e tempo de aviso fixos.
- As ferramentas externas existentes não têm voz pt-BR natural nem o jeito de falar do rádio brasileiro, e algumas pesam no sistema.

**Impacto de não fazer:** o piloto brasileiro continua sem um aviso confiável e na sua língua. Um aviso atrasado, falso ou que derruba o FPS é pior do que nenhum: faz o piloto desligar a ferramenta.

## 3. Objetivo

Avisar o piloto, por voz em pt-BR e a tempo de evitar o toque, sobre carros ao seu lado, sem custo perceptível de desempenho e sem configuração para começar.

### Métricas de sucesso

- Aviso em até 30 ms (p99) depois do frame de telemetria (RN-30).
- Menos de 1% de um núcleo de CPU com o jogo rodando (RN-32).
- Os 18 itens do roteiro manual aprovados em cada jogo suportado (`docs/testes/manual.md`). O LMU foi aprovado em 2026-12-01.

## 4. Escopo

### 4.1. Dentro do escopo

- Detecção de sobreposição lateral: livre, esquerda, direita, três lado a lado (no meio, dois na esquerda, dois na direita).
- Avisos por voz, com repetição enquanto dura a sobreposição e aviso de lado livre.
- Modo oval ("por dentro" e "por fora").
- Silêncio automático: pit lane, replay ou câmera em outro carro, velocidade baixa, volta de formação e fora de sessão.
- Jogos: **Le Mans Ultimate** (entregue), mais **Automobilista 2**, **ACC** e **iRacing** (bloqueados até haver a fonte oficial de cada layout).
- Detecção automática do jogo, com conexão e desconexão sozinhas.
- Pacotes de voz (`.rspack`), humanos ou TTS, com catálogo de frases por chave, variações, reserva por idioma e efeito de rádio.
- PackTool, a ferramenta de linha de comando que gera, valida e toca os pacotes.
- Tray (status, ligar/desligar, testar voz, silenciar por 10 minutos, configurações, sair) e janela de configurações (Painel com radar, Jogos, Spotter, Voz e idioma, Áudio e rádio).
- Interface em pt-BR e en, com troca sem reiniciar.
- Configurações persistidas e, como evolução, perfis por jogo.
- Instalador, zip portátil e atualização automática pelas releases do GitHub, com assinatura de código.
- Gravação e replay de telemetria para testes (`rsrecorder`).

### 4.2. Fora do escopo

- Mensagens de corrida (tempo de volta, posição, gaps, bandeiras, combustível): ficam para o PRD-002 (`docs/backlog.md`).
- Reconhecimento de voz, overlay na tela, integração com streaming ou Discord.
- TTS em tempo real (ADR-005).
- macOS e Linux.
- Qualquer envio de dados para fora da máquina, além da checagem de atualização.
- Jogos além dos quatro listados.

## 5. Personas e usuários impactados

| Persona | Papel | Como interage com a feature |
|---------|-------|----------------------------|
| Piloto | Joga corridas online ou offline no PC | Instala, deixa no tray, ouve os avisos; às vezes ajusta tempos, volume e voz na janela |
| Criador de voz | Locutor ou contribuidor da comunidade | Grava ou gera frases e monta um `.rspack` com o PackTool |
| Mantenedor | Desenvolve o app | Grava sessões com o `rsrecorder`, roda os replays e mede o desempenho |

## 7. Fluxos

### 7.1. Fluxo principal: do jogo ao aviso

```mermaid
flowchart TD
    A[App no tray: Aguardando um jogo] --> B{Jogo aberto e habilitado?}
    B -->|Não| A
    B -->|Sim| C[Conecta na telemetria]
    C --> D{Em sessão, pilotando, fora do pit e acima da velocidade mínima?}
    D -->|Não| E[Silêncio]
    E --> D
    D -->|Sim| F{Rival sobreposto ao lado, confirmado?}
    F -->|Não| G{Algum lado anunciado ficou livre?}
    G -->|Sim| H[Fala lado livre]
    G -->|Não| D
    F -->|Sim, novo| I[Fala lado ou três lado a lado]
    F -->|Sim, continua| J[Fala Segura a cada intervalo]
    H --> D
    I --> D
    J --> D
```

1. O app detecta o jogo e conecta sozinho (RN-20).
2. A cada frame, o spotter verifica se está em condição de falar (RN-07).
3. Ele classifica cada rival por lado e anuncia as mudanças confirmadas (RN-01 a RN-06).
4. Quando um lado anunciado fica livre, ele avisa depois de uma espera curta (RN-05).

### 7.2. Fluxo do criador de voz

```mermaid
flowchart LR
    A[packtool script] --> B[Roteiro de frases por chave]
    B --> C{Tipo}
    C -->|humano| D[Locutor grava WAVs]
    C -->|tts| E[packtool tts com Piper]
    D --> F[packtool build]
    E --> F
    F --> G[packtool validate]
    G --> H[.rspack pronto]
    H --> I[packtool ouvir]
```

### 7.3. Desvios e erros

- **Jogo fechado durante a sessão:** volta a "Aguardando um jogo" em até ~5 s (RN-21, CA-19).
- **Jogo no menu ou carregando:** silêncio, e o status mostra "Jogo aberto, aguardando sessão" (RN-22, CA-20).
- **Layout da telemetria incompatível:** avisa o usuário em vez de ler dado errado (RN-23, CA-21).
- **Frase ausente no pacote:** usa a reserva e registra a falta (RN-14, CA-14).
- **Pacote inválido ou ausente:** usa o pacote padrão do idioma (RN-15, CA-15).
- **Arquivo de configuração inválido:** volta ao padrão sem travar (RN-25, CA-24).
- **Erro no processamento de um frame:** o spotter continua no frame seguinte (RN-09, CA-09).
- **Dispositivo de áudio removido:** a saída é reaberta no padrão do Windows e volta ao escolhido quando ele reaparece (RN-29). Este desvio não tem cenário próprio.
- **Sem internet na checagem de atualização:** o app segue sem aviso nem erro (RN-28, CA-27).

## 8. Regras de negócio

### Detecção e avisos

- **RN-01:** Um rival está ao lado quando:
  - a distância lateral até o jogador, medida no eixo do carro do jogador, é de até 8 m;
  - e os carros se sobrepõem no sentido do comprimento, considerando o tamanho dos carros.
- **RN-02:** Cada lado (esquerda e direita) tem um destes estados: livre, um carro ou dois carros. O anúncio segue a combinação dos dois lados:
  - um carro de um lado só: "carro na esquerda" ou "carro na direita";
  - um carro de cada lado: "três lado a lado, você no meio";
  - dois carros no mesmo lado: "dois na esquerda" ou "dois na direita", desde que os anúncios de três lado a lado estejam ligados.
- **RN-03:** Uma sobreposição nova só é anunciada quando:
  - dura pelo menos o tempo de confirmação (padrão 0 ms, configurável);
  - a diferença de velocidade com o rival é de até 12 m/s;
  - e, quando o jogo informa o rumo do rival, a diferença de rumo é de até 60°.
  - A passagem de um carro para dois do mesmo lado exige 500 ms de confirmação.
- **RN-04:** Enquanto a sobreposição continua, o spotter repete "Segura!" no intervalo configurado (padrão 3 s).
- **RN-05:** O lado livre só é anunciado se a sobreposição daquele lado tiver sido anunciada antes. O anúncio sai depois da espera de "livre" (padrão 150 ms, ou 500 ms no modo oval). Se os dois lados ficarem livres, o anúncio é "Tá limpo!".
- **RN-06:** Carros em fila indiana do mesmo lado, um atrás do outro na mesma faixa, contam como um carro só.
- **RN-07:** O spotter fica em silêncio quando:
  - o jogador está no pit lane;
  - está em replay ou com a câmera em outro carro;
  - está abaixo da velocidade mínima (padrão 36 km/h);
  - está em volta de formação, quando o jogo informa;
  - ou está fora de sessão (menu, carregamento).
- **RN-08:** Rivais no pit lane são ignorados quando a opção correspondente está ligada (padrão: ligada).
- **RN-09:** O estado de cada rival é guardado pelo id do carro no jogo, não pela posição na lista. A reordenação da lista não gera falso "livre" nem repetição de aviso. Um erro ao processar um frame não derruba o spotter (ADR-008).
- **RN-10:** As dimensões do carro vêm do jogo quando ele as informa. Senão, valem as das configurações (padrão 4,5 × 1,8 m).
- **RN-11:** No modo oval, "esquerda" e "direita" viram "por dentro" e "por fora", conforme o lado de dentro configurado (padrão: esquerda), inclusive nos anúncios de livre e de três lado a lado.
- **RN-12:** No iRacing, a indicação de lado vem do próprio jogo e alimenta as mesmas regras de anúncio (RN-02 a RN-05).

### Voz

- **RN-13:** Toda frase é identificada por uma chave estável do catálogo (ex.: `spotter.car_left`), com variações por idioma. A cada aviso, uma variação é sorteada sem repetir a anterior.
- **RN-14:** Quando falta uma chave no pacote escolhido, a frase vem de outro pacote do mesmo idioma e, depois, de um pacote em inglês. Toda reserva usada é registrada, e as reservas são resolvidas ao carregar o pacote (ADR-005).
- **RN-15:** Cada pacote declara:
  - id, nome, idioma (BCP-47), tipo (`human` ou `tts`) e versão;
  - se o efeito de rádio já vem aplicado.
  - Ao carregar, o pacote é validado e as chaves ausentes são listadas. Um pacote inválido não é usado.
- **RN-16:** O aviso do spotter interrompe a fala que estiver tocando, inclusive o teste de voz. Os avisos de ligar, desligar e testar o rádio usam a fila normal.
- **RN-17:** O efeito de rádio é aplicado em tempo real nos pacotes sem rádio pré-aplicado, com intensidade, compressão e chiado ajustáveis e um bipe de abertura opcional. O aviso não espera o bipe terminar.
- **RN-18:** O PackTool gera o roteiro de gravação a partir do catálogo, gera o áudio por TTS (Piper), normaliza o volume a −16 LUFS, monta, valida e toca o `.rspack`. Só são distribuídas vozes com licença que permita redistribuição.
- **RN-19:** Um pacote oficial cobre 100% das chaves do spotter no seu idioma. O pacote em inglês serve de reserva.

### Operação

- **RN-20:** O app detecta o jogo habilitado que está aberto e conecta sozinho, sem plugin e sem configuração no jogo. Jogos desabilitados nas configurações são ignorados.
- **RN-21:** Quando o jogo fecha ou para de publicar dados por 5 s, o app desconecta e volta a aguardar.
- **RN-22:** O status mostrado na interface distingue estes estados: aguardando um jogo, jogo aberto aguardando a sessão, e conectado com a frequência dos dados.
- **RN-23:** Se o layout publicado pelo jogo não bater com o esperado, o app não lê os dados e avisa o usuário (ADR-003). O layout é conferido assim:
  - **Tamanho:** sempre.
  - **Versão do layout:** quando o jogo a publica.
  - **Invariantes documentadas no SDK** (limites de contagem, índices e faixas de campos): quando o jogo não publica versão do layout, como o LMU. Uma invariante quebrada só conta se durar vários frames seguidos.
- **RN-24:** Pelo tray, o usuário pode:
  - ligar e desligar o spotter, com aviso falado;
  - testar a voz;
  - silenciar por 10 minutos, com o horário de fim no tray;
  - abrir as configurações;
  - e sair.
- **RN-25:** As configurações ficam em `%APPDATA%\RaceSpotter\settings.json`:
  - são gravadas de forma atômica 600 ms depois da última mudança;
  - mudanças valem em tempo real, sem reiniciar;
  - um arquivo ausente ou inválido vira o padrão.
- **RN-26:** O usuário pode ter perfis de configuração por jogo.
- **RN-27:** A interface tem textos em pt-BR e en, e a troca de idioma vale na hora.
- **RN-28:** O app checa a atualização nas releases do GitHub, e é a única comunicação de rede dele. Sem rede, nada muda para o usuário (ADR-007).
- **RN-29:** O usuário pode escolher o dispositivo de saída de áudio, ajustar o volume e escolher o pacote de voz.

### Desempenho e distribuição

- **RN-30:** Do frame de telemetria ao início do som: p99 ≤ 30 ms. Interrupção da fala atual: ≤ 10 ms (ADR-002, ADR-004).
- **RN-31:** O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.
- **RN-32:** CPU média abaixo de 1% de um núcleo com o jogo rodando.
- **RN-33:** Memória residente abaixo de 150 MB com um pacote carregado.
- **RN-34:** Nenhuma alocação de memória por frame no caminho entre a leitura da telemetria e o disparo do aviso, e nenhuma pausa de GC acima de 1 ms causada por ele (ADR-002).
- **RN-35:** O app fica pronto em até 1,5 s, sem contar o carregamento do pacote, que roda em segundo plano.
- **RN-36:** A distribuição tem:
  - um `Setup.exe` único, que instala sem admin e sem runtime;
  - atualização automática;
  - um zip portátil;
  - binários assinados (Authenticode) (ADR-007).

## 9. Critérios de aceite

```gherkin
Funcionalidade: Avisos de carro ao lado

  Cenário [CA-01]: Carro se aproxima por trás pela esquerda
    Dado que o jogador está em sessão, a 150 km/h, fora do pit (RN-07)
    Quando um rival se aproxima por trás e fica sobreposto pela esquerda (RN-01)
    Então o spotter anuncia "carro na esquerda" (RN-02)

  Cenário [CA-02]: Sobreposição continua
    Dado que "carro na esquerda" foi anunciado
    Quando o rival continua sobreposto por mais de 3 s
    Então o spotter repete "Segura!" a cada 3 s (RN-04)

  Cenário [CA-03]: Rival passa e o lado fica livre
    Dado que "carro na esquerda" foi anunciado
    Quando o rival deixa de estar sobreposto por mais de 150 ms
    Então o spotter anuncia "limpo na esquerda" (RN-05)

  Cenário [CA-04]: Livre sem anúncio anterior não é falado
    Dado que um rival ficou sobreposto por menos que o tempo de confirmação
    Quando ele deixa de estar sobreposto
    Então nenhum aviso de livre é falado (RN-03, RN-05)

  Cenário [CA-05]: Três lado a lado com o jogador no meio
    Dado que há um rival sobreposto à esquerda
    Quando outro rival fica sobreposto à direita
    Então o spotter anuncia "três lado a lado, você no meio" (RN-02)

  Cenário [CA-06]: Dois carros do mesmo lado em faixas diferentes
    Dado que os anúncios de três lado a lado estão ligados
    E há um rival sobreposto à direita
    Quando um segundo rival fica sobreposto à direita, em outra faixa, por 500 ms
    Então o spotter anuncia "dois na direita" (RN-02, RN-03)

  Cenário [CA-07]: Fila indiana conta como um carro
    Dado que dois rivais estão à esquerda, um atrás do outro, na mesma faixa
    Quando eles passam pelo jogador
    Então o spotter anuncia um único "carro na esquerda" (RN-06)
    E não anuncia três lado a lado

  Cenário [CA-08]: Os dois lados ficam livres
    Dado que havia um rival anunciado de cada lado
    Quando os dois deixam de estar sobrepostos
    Então o spotter anuncia "Tá limpo!" (RN-05)

  Cenário [CA-09]: Reordenação da lista durante a sobreposição
    Dado que "carro na direita" foi anunciado para o rival de id 7
    Quando a lista de carros do jogo muda de ordem e o rival 7 continua sobreposto
    Então nenhum "limpo na direita" é falado
    E "carro na direita" não é repetido (RN-09)

  Cenário [CA-10]: Rival atravessado ou rodando ao lado
    Dado que o jogo informa o rumo dos rivais
    Quando um rival rodado, com mais de 60° de diferença de rumo, fica ao lado
    Então nenhuma sobreposição nova é anunciada (RN-03)

  Esquema do Cenário [CA-11]: Silêncio automático
    Dado que um rival está sobreposto à esquerda
    Quando o jogador está em <situacao>
    Então nenhum aviso é falado (RN-07)

    Exemplos:
      | situacao                       |
      | pit lane                       |
      | replay                         |
      | câmera em outro carro          |
      | velocidade abaixo de 36 km/h   |
      | volta de formação              |
      | menu do jogo                   |

  Cenário [CA-12]: Rival no pit lane é ignorado
    Dado que a opção de ignorar carros no pit está ligada
    Quando um rival entrando no pit lane fica ao lado do jogador
    Então nenhum aviso é falado (RN-08)

  Cenário [CA-13]: Modo oval
    Dado que o modo oval está ligado com o lado de dentro à esquerda
    Quando um rival fica sobreposto à esquerda e depois sai
    Então o spotter anuncia "por dentro" e depois "limpo por dentro" (RN-11)
    E a espera do livre é de 500 ms (RN-05)

  Cenário [CA-25]: Indicação de lado nativa do iRacing
    Dado que o jogo conectado é o iRacing
    Quando o jogo indica carro à esquerda
    Então o spotter anuncia "carro na esquerda" pelas mesmas regras (RN-12)

Funcionalidade: Voz

  Cenário [CA-14]: Frase ausente usa a reserva
    Dado que o pacote escolhido não tem a chave "spotter.clear_all_round"
    E existe um pacote em inglês com essa chave
    Quando o pacote é carregado
    Então "spotter.clear_all_round" toca a frase do pacote em inglês (RN-14)
    E a reserva fica registrada no log

  Cenário [CA-15]: Pacote inválido não é usado
    Dado que o pacote escolhido tem o manifesto corrompido
    Quando o app carrega os pacotes
    Então o pacote é rejeitado com a lista do que falta (RN-15)
    E o app usa o pacote padrão do idioma

  Cenário [CA-16]: Variação não se repete em sequência
    Dado que "spotter.still_there" tem três variações no pacote
    Quando o aviso é falado duas vezes seguidas
    Então as duas falas usam variações diferentes (RN-13)

  Cenário [CA-17]: Spotter interrompe o teste de voz
    Dado que o teste de voz está tocando
    Quando surge um "carro na esquerda"
    Então o teste é cortado em até 10 ms e o aviso toca (RN-16, RN-30)

  Cenário [CA-18]: Cobertura dos pacotes oficiais
    Dado os pacotes oficiais pt-BR (Faber) e en (Joe)
    Quando rodo "packtool validate" contra o catálogo
    Então cada pacote cobre 100% das chaves do spotter (RN-19)

  Cenário [CA-28]: Efeito de rádio
    Dado que o pacote não tem rádio pré-aplicado e o rádio está ligado
    Quando um aviso toca
    Então o som sai com passa-faixa, compressão e o chiado configurado (RN-17)
    E o aviso não espera o bipe de abertura terminar

Funcionalidade: Conexão com o jogo

  Cenário [CA-19]: Conecta e desconecta sozinho
    Dado que o app está no tray mostrando "Aguardando um jogo"
    Quando abro o Le Mans Ultimate e entro na pista
    Então em até 2 s o Painel mostra "Conectado ao Le Mans Ultimate" com a frequência dos dados (RN-20, RN-22)
    E ao fechar o jogo o Painel volta a "Aguardando um jogo" em até ~5 s (RN-21)

  Cenário [CA-20]: Jogo aberto no menu
    Dado que o Le Mans Ultimate está aberto no menu, sem sessão
    Quando olho o Painel
    Então ele mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz (RN-22)
    E ao entrar na pista a leitura passa a seguir os eventos do jogo, sem polling (RN-31)

  Cenário [CA-21]: Layout incompatível depois de um update do jogo
    Dado que o jogo publica a memória com tamanho diferente do esperado, versão de layout diferente ou dados que quebram as invariantes do SDK por vários frames seguidos
    Quando o app tenta conectar ou ler
    Então ele não lê os dados e mostra um aviso de versão incompatível (RN-23)

  Cenário [CA-22]: Jogo desabilitado é ignorado
    Dado que o Le Mans Ultimate está desabilitado em Jogos
    Quando abro o jogo
    Então o app continua em "Aguardando um jogo" (RN-20)

Funcionalidade: Controle e configurações

  Cenário [CA-23]: Ações do tray
    Dado que o app está no tray
    Quando desligo o spotter
    Então ouço "Spotter fora." e nenhum aviso é falado até religar (RN-24)
    E ao escolher "Silenciar por 10 minutos" o tray mostra até quando fica em silêncio

  Cenário [CA-24]: Configurações persistem e valem na hora
    Dado que mudo o intervalo de "Segura!" para 5 s
    Quando a próxima sobreposição dura mais de 5 s
    Então "Segura!" é repetido a cada 5 s, sem reiniciar (RN-25)
    E depois de reiniciar o app o valor continua 5 s
    Mas se o settings.json estiver corrompido o app abre com os padrões

  Cenário [CA-26]: Troca de idioma da interface
    Dado que a interface está em pt-BR
    Quando escolho "English" em Voz e idioma
    Então todos os textos da janela e do tray mudam para inglês na hora (RN-27)

  Cenário [CA-27]: Atualização
    Dado que existe uma release mais nova no GitHub
    Quando o app checa atualização
    Então o tray oferece instalar a nova versão (RN-28)
    Mas sem internet o app segue normalmente, sem mensagem de erro

  Cenário [CA-29]: Perfil por jogo
    Dado que tenho um perfil para o LMU com carro de 5 m e outro para o ACC com 4,6 m
    Quando conecto em cada jogo
    Então o spotter usa as dimensões do perfil do jogo conectado (RN-26, RN-10)

  Cenário [CA-30]: Dispositivo de saída
    Dado que escolho o headset como dispositivo de saída
    Quando um aviso toca
    Então ele sai no headset, mesmo que o padrão do Windows seja outro (RN-29)

Funcionalidade: Desempenho e distribuição

  Cenário [CA-31]: Metas de desempenho
    Dado a máquina de referência e o benchmark com 64 carros
    Quando rodo os benchmarks e o audioprobe
    Então o motor do spotter aloca 0 B por frame (RN-34)
    E a latência do pedido ao som tem p99 ≤ 30 ms (RN-30)
    E o app no tray com o jogo rodando usa menos de 1% de CPU e menos de 150 MB (RN-32, RN-33)

  Cenário [CA-32]: Instalação e atualização sem atrito
    Dado um Windows 11 sem .NET instalado e sem admin
    Quando rodo o Setup.exe da release
    Então o app instala e abre no tray (RN-36, RN-35)
    E o Windows não bloqueia o executável, que tem assinatura válida
```

## 11. Integrações e dados

### 11.1. Sistemas envolvidos

| Sistema | Integração |
|---|---|
| Le Mans Ultimate | Memória compartilhada `LMU_Data`, com trava e eventos do SDK (`docs/telemetry/lmu.md`) |
| Automobilista 2 | Memória compartilhada `$pcars2$` (formato pCARS2) |
| ACC | Memória compartilhada `acpmf_physics`, `_graphics` e `_static` |
| iRacing | irsdk: memória `IRSDKMemMapFileName` e evento `IRSDKDataValidEvent` |
| Windows | WASAPI (áudio) e tray |
| GitHub Releases | Feed do Velopack para atualização |
| Piper | Processo externo, só no PackTool |

### 11.2. Dados consumidos

Por frame, de cada carro: id, posição X/Z, rumo, velocidade, se está no pit. Também a fase da sessão, o controle do carro (jogador, IA ou replay) e, quando o jogo informa, as dimensões do carro e a indicação de lado.

### 11.3. Dados produzidos / persistidos

- `%APPDATA%\RaceSpotter\settings.json`: configurações.
- Log local de reservas de frase e de erros.
- `.rsrec`: gravações de telemetria (só quando o `rsrecorder` é usado).
- `.rspack`: pacotes gerados pelo PackTool.
- Nenhum dado sai da máquina.

## 12. Diagrama de estados

Estado de cada lado do spotter (RN-02 a RN-05):

```mermaid
stateDiagram-v2
    [*] --> Livre
    Livre --> Confirmando: rival sobreposto
    Confirmando --> Livre: some antes da confirmação (sem aviso)
    Confirmando --> Anunciado: confirmado / fala lado
    Anunciado --> Anunciado: a cada 3 s / fala Segura
    Anunciado --> AguardandoLivre: rival sai
    AguardandoLivre --> Anunciado: rival volta antes da espera
    AguardandoLivre --> Livre: espera concluída / fala livre
```

## 14. Restrições e premissas

- **Restrição:** só Windows 10/11 x64.
- **Restrição:** os headers dos SDKs não podem ser redistribuídos, então os layouts são reimplementados em C# a partir da fonte oficial.
- **Restrição:** só são distribuídas vozes com licença que permita redistribuição (CC0).
- **Restrição:** custo zero; a assinatura de código usa o plano grátis da SignPath Foundation.
- **Premissa:** o jogo publica a telemetria em memória compartilhada sem precisar de plugin. Isso foi confirmado no LMU.

## 15. Riscos e dependências

| Tipo | Descrição | Mitigação / Plano |
|------|-----------|-------------------|
| Risco | Update do jogo muda o layout | RN-23, gravação `.rsrec` para reproduzir, atualização automática |
| Risco | Aviso falso ou atrasado tira a confiança | Cenários e replays na CI, roteiro manual de 18 itens, tempos configuráveis |
| Risco | Windows bloqueia o exe sem assinatura | Aviso no README; RN-36 com a SignPath |
| Dependência | Fonte oficial do layout do AMS2, do ACC e do iRacing | Adaptadores bloqueados até haver a fonte |
| Dependência | Aprovação da SignPath Foundation | Inscrição pelo mantenedor; até lá, releases sem assinatura |

## 16. Questões em aberto

- [ ] Perfis por jogo (RN-26): o perfil é escolhido automaticamente pelo jogo conectado ou também pode ser escolhido à mão? — *responsável: Alexsir-Wolf*

## 17. Referências

- Arquitetura: `docs/architecture/proposta-arquitetural.md`
- Roteiro manual: `docs/testes/manual.md`
- Telemetria do LMU: `docs/telemetry/lmu.md`
- Pacotes de voz: `docs/voice-packs/`
- Backlog: `docs/backlog.md`
- Interface: `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
- Plano: `docs/plans/PLAN-001-spotter-por-voz.md`
