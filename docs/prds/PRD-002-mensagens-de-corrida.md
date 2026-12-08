# PRD: Mensagens de corrida por voz

**Cliente/Produto:** RaceSpotter (open source, MIT)
**Autor:** Alexsir-Wolf
**Data:** 2026-12-08
**Status:** Rascunho

> Os IDs continuam a numeração do PRD-001 (RN-01 a RN-36, CA-01 a CA-32). Assim, um `RN-XX` ou `CA-XX` citado em plano, commit ou review aponta para um só documento. Este PRD vale só para o Le Mans Ultimate. Os outros jogos ficam para quando os adaptadores deles existirem.

---

## 1. Visão geral

Hoje o RaceSpotter só fala sobre o carro ao lado. Com este PRD, ele passa a falar também da corrida, como o engenheiro no rádio:
- bandeiras e momentos da corrida ("Amarela no setor 2", "Safety car na pista", "Última volta!");
- tempo de volta e posição ("1 minuto, 32 e 4. Três décimos mais lento", "Ganhou uma posição. P5 na classe");
- gaps para o carro da frente e o de trás;
- pit, combustível e energia virtual ("Energia para 3 voltas", "Box nesta volta", "Limitador!").

As frases e as vozes são do RaceSpotter, pré-geradas nos pacotes de voz. Nenhum áudio do jogo é reutilizado. O spotter continua com prioridade total: nenhuma mensagem de corrida atrapalha um aviso de carro ao lado.

## 2. Problema e contexto

**Problema:** para saber o tempo de volta, a posição, o gap ou quanto combustível resta, o piloto precisa olhar o painel do jogo. Isso quer dizer tirar os olhos da pista ou navegar entre telas do MFD no meio da corrida. Uma bandeira amarela num setor ou a bandeira azul passam despercebidas.

**Contexto atual:**
- O LMU tem rádio próprio, em inglês, com voz e conteúdo fixos.
- O RaceSpotter já lê a telemetria do LMU (`LMU_Data`), e ela traz também os dados de scoring: voltas, setores, posição, gaps, bandeiras, fase da sessão, pit e combustível.
- A fila do mixer já distingue o aviso do spotter, que interrompe tudo, das falas normais (RN-16).

**Impacto de não fazer:** o piloto continua dependendo do painel e do rádio do jogo em inglês. O RaceSpotter fica restrito a um caso de uso e perde o motivo para ficar sempre ligado.

## 3. Objetivo

Informar o piloto por voz, em pt-BR e sem tirar os olhos da pista, sobre bandeiras, tempo de volta, posição, gaps, combustível e energia no Le Mans Ultimate, sem atrasar nenhum aviso do spotter.

### Métricas de sucesso

- Nenhum aviso do spotter atrasado por mensagem de corrida: o p99 do RN-30 se mantém com as mensagens ligadas.
- Zero alocação por frame no caminho da telemetria, com as mensagens ligadas (RN-34).
- Roteiro manual das mensagens aprovado numa corrida multiclasse do LMU com safety car (`docs/testes/manual.md`).

## 4. Escopo

### 4.1. Dentro do escopo

- Quatro categorias de mensagens, todas no LMU:
  - **Bandeiras e corrida:** amarela no setor e pista limpa; safety car / full course yellow; bandeira azul; largada; última volta; tempo restante; bandeira quadriculada.
  - **Volta e posição:** tempo de volta, melhor volta, delta para a melhor; posição geral ou na classe e mudança de posição.
  - **Gaps:** carro da frente e de trás, com tendência.
  - **Pit, combustível e energia:** voltas restantes de combustível ou energia virtual, alertas, "Box nesta volta" e limitador.
- Regras por tipo de sessão (treino, classificação, corrida).
- Prioridade sobre as mensagens de corrida: o spotter sempre primeiro, com validade e descarte de mensagens velhas.
- Leitor de números em pt-BR e en para tempos, deltas, gaps, posições e contagens.
- Novas chaves no catálogo de frases e nos pacotes oficiais (Faber pt-BR e Joe en), com os clipes de números.
- Configurações: chave geral e uma chave por categoria, numa página própria da janela, com textos em pt-BR e en.
- Histórico do Painel com as mensagens de corrida faladas e aviso na página Voz e idioma quando a voz oficial é usada como reserva.

### 4.2. Fora do escopo

- **Outros jogos (AMS2, ACC, iRacing):** dependem dos adaptadores (T-10 a T-12). As regras foram escritas sobre conceitos genéricos (bandeira, gap, volta) para serem reaproveitadas depois.
- **Estratégia:** número de paradas, janela de pit, consumo-alvo, pneus e clima.
- **Volume próprio para as mensagens de corrida:** elas usam o volume e o efeito de rádio do spotter.
- **Ativação por mensagem individual:** o controle é por categoria.
- **Comandos de voz** ou pedido de informação por botão ("qual meu gap?").
- **Reaproveitar áudio do jogo:** o pacote de comentários do LMU serve só como referência dos nomes dos eventos.
- **TTS em tempo real:** as frases dinâmicas são montadas com clipes pré-gerados (ADR-005).

## 5. Personas e usuários impactados

| Persona | Papel | Como interage com a feature |
|---------|-------|----------------------------|
| Piloto | Corre no LMU offline ou online | Ouve as mensagens; liga e desliga categorias na janela de configurações |
| Criador de voz | Contribuidor da comunidade | Grava ou gera as novas chaves (frases de corrida e números) no `.rspack` |
| Mantenedor | Desenvolve o app | Valida com replays de telemetria (`.rsrec`) e com o roteiro manual |

## 7. Fluxos

### 7.1. Fluxo principal: do evento à fala

```mermaid
flowchart TD
    A[Frame de telemetria do LMU] --> B[Spotter: caminho crítico, sem mudança]
    A --> C{Evento de corrida detectado?}
    C -->|Não| A
    C -->|Sim| D{Categoria ligada e sessão permite?}
    D -->|Não| A
    D -->|Sim| E[Mensagem pendente, com prioridade e validade]
    E --> F{Spotter falando ou carro ao lado?}
    F -->|Sim| G{Validade expirou?}
    G -->|Não| F
    G -->|Sim| H[Descarta]
    F -->|Não| I[Fala na fila normal do mixer]
    I --> J{Spotter interrompeu?}
    J -->|Sim| H
    J -->|Não| A
```

1. A cada frame, o spotter segue como hoje (PRD-001).
2. Fora do caminho crítico do spotter, os dados de scoring são comparados com o estado anterior para detectar eventos: cruzou a linha, bandeira mudou, entrou no pit etc. (RN-37).
3. Um evento vira mensagem só se a categoria estiver ligada e a sessão permitir (RN-38, RN-41).
4. A mensagem espera o spotter ficar livre e respeita a prioridade e a validade. Se a validade expirar, ela é descartada (RN-42, RN-43).

### 7.2. Fluxo de uma passagem pela linha (corrida)

```mermaid
flowchart LR
    A[Cruza a linha] --> B[Tempo da volta + delta ou Melhor volta]
    B --> C[Posição, se mudou]
    C --> D[Gaps frente e trás]
    D --> E[Combustível/energia]
```

As mensagens da linha saem em sequência, nessa ordem, e cada uma é uma mensagem separada para a prioridade e a validade (RN-43). Bandeiras e alertas de pit que ocorrem ao mesmo tempo passam na frente (RN-43).

### 7.3. Desvios e erros

- **Carro ao lado quando a mensagem ia tocar:** a mensagem espera e, se a validade expirar, é descartada (RN-42, CA-36).
- **Spotter interrompe uma mensagem em andamento:** a mensagem é descartada, sem repetir (RN-42, CA-37).
- **Pacote sem as frases de corrida:** a mensagem inteira sai na voz oficial do mesmo idioma (RN-44, CA-38).
- **Volta inválida ou sem tempo** (volta de saída do pit, tempo zerado ou negativo): o tempo não é falado (RN-47, CA-43).
- **Combustível sem histórico** (menos de uma volta completa em condição de corrida): não fala voltas restantes (RN-53, CA-53).
- **Replay, câmera em outro carro, fora de sessão:** nenhuma mensagem de corrida (RN-40, CA-35).
- **Layout incompatível ou jogo desconectado:** nenhuma mensagem. Os dados não são lidos (RN-23).

## 8. Regras de negócio

### Geral

- **RN-37:** As mensagens de corrida são detectadas a partir da telemetria do LMU, comparando cada frame com o estado anterior. A detecção não pode atrasar o spotter nem alocar memória por frame no caminho da telemetria (RN-30, RN-34, ADR-002, ADR-009). Valores que mudam por um só frame e voltam não geram mensagem.
- **RN-38:** As configurações têm uma chave geral "Mensagens de corrida" e uma chave por categoria: bandeiras e corrida; volta e posição; gaps; pit, combustível e energia. Mudanças valem na hora (RN-25). A chave geral desligada silencia todas as categorias sem mudar a escolha de cada uma.
- **RN-39:** O `settings.json` ganha os campos das mensagens de corrida, com migração do formato anterior no carregamento (RN-25). Quem atualiza recebe tudo ligado.
- **RN-40:** As mensagens de corrida seguem o silêncio geral do app:
  - spotter desligado no tray, ou silenciado por 10 minutos (RN-24);
  - fora de sessão, replay ou câmera em outro carro (RN-07).

  Elas não seguem o silêncio de pit e de velocidade baixa do spotter, porque o limitador e o "Box nesta volta" são falados no pit ou perto dele.
- **RN-41:** O que fala em cada tipo de sessão (campo de sessão do LMU):

  | Categoria | Treino e warmup | Classificação | Corrida |
  |---|---|---|---|
  | Bandeiras e corrida | Amarela, pista limpa, azul, safety car | Amarela, pista limpa, azul, safety car, tempo restante | Todas |
  | Volta e posição | Tempo, melhor volta, delta | Tempo, melhor volta, delta | Tempo, melhor volta, delta, posição |
  | Gaps | — | — | Frente e trás |
  | Pit, combustível e energia | Todas | Todas | Todas |

  A volta de formação fica em silêncio até a largada (RN-07), menos o limitador.

### Prioridade e fila

- **RN-42:** O aviso do spotter tem prioridade absoluta:
  - nenhuma mensagem de corrida começa enquanto um lado está anunciado; ela espera o lado livre ("Tá limpo");
  - um aviso do spotter interrompe a mensagem de corrida em andamento, como já faz com o teste de voz (RN-16), e a mensagem interrompida é descartada;
  - cada mensagem tem validade de 5 s a partir do evento; se não começar a tocar nesse prazo, é descartada.
- **RN-43:** Entre as mensagens de corrida pendentes, a ordem de prioridade é:
  1. bandeiras, safety car, largada e quadriculada;
  2. alertas de pit ("Limitador!", "Box nesta volta", combustível ou energia com 3 voltas ou menos);
  3. tempo de volta e melhor volta;
  4. posição;
  5. gaps;
  6. combustível e energia de rotina.

  Na mesma prioridade, vale a ordem de chegada. Uma mensagem nova de um tipo substitui a pendente do mesmo tipo (por exemplo, duas mudanças de bandeira no mesmo setor). Uma mensagem de corrida nunca interrompe outra.

### Voz e números

- **RN-44:** As frases de corrida têm chaves próprias no catálogo (`race.*`), com variações por idioma (RN-13). Se o pacote escolhido não tem alguma chave de uma mensagem, a mensagem inteira toca com o pacote oficial do mesmo idioma. Nunca se misturam duas vozes na mesma mensagem. O spotter continua no pacote escolhido. O uso da reserva é registrado no log, como na RN-14, e a página Voz e idioma avisa que as mensagens de corrida usam a voz oficial (ADR-009).
- **RN-45:** As frases dinâmicas são montadas com clipes pré-gerados do pacote (ADR-005, ADR-009). O leitor de números cobre, em pt-BR e en:
  - **Tempo de volta:** minutos, segundos e décimos ("1 minuto, 32 e 4"); abaixo de 1 minuto, só segundos e décimos.
  - **Delta e gap:** em décimos até 0,9 s ("três décimos"), e em segundos e décimos a partir de 1 s ("1 e 2").
  - **Posição:** "P" e o número, de 1 a 104.
  - **Contagens:** voltas e minutos, de 1 a 99.
  - **Concordância de gênero e o "e" do pt-BR:** "um minuto", "duas voltas", "trinta e dois".
- **RN-46:** As mensagens de corrida usam o dispositivo, o volume e o efeito de rádio do spotter (RN-17, RN-29). Os pacotes oficiais Faber (pt-BR) e Joe (en) cobrem 100% das chaves `race.*` (RN-19).

### Volta e posição

- **RN-47:** Ao cruzar a linha com uma volta válida:
  - se a volta é a melhor do piloto na sessão: "Melhor volta" e o tempo;
  - senão: o tempo e o delta para a melhor volta, com "mais lento" ou "mais rápido". Delta de até 0,05 s é falado como "no mesmo tempo".

  Não fala o tempo quando a volta não tem tempo válido (zero ou negativo), nem na volta de saída do pit. A primeira volta válida da sessão fala só o tempo.
- **RN-48:** Na corrida, ao cruzar a linha, a posição é falada quando mudou desde a passagem anterior ("Ganhou uma posição. P5", "Perdeu duas posições. P7"). Na primeira passagem da corrida, a posição é falada sempre.
- **RN-49:** Corrida multiclasse é a que tem mais de uma classe de carro (campo de classe do LMU). Nela, posição e gaps consideram só os carros da classe do piloto, e a posição é falada "na classe" ("P3 na classe"). Na corrida de classe única, a posição é a geral.

### Gaps

- **RN-50:** Na corrida, ao cruzar a linha, depois do tempo e da posição, são falados o gap para o carro da frente e o de trás da mesma classe (RN-49). A tendência é a variação desde a passagem anterior:
  - **ganhando:** o gap da frente diminuiu 0,2 s ou mais, ou o de trás aumentou 0,2 s ou mais;
  - **perdendo:** o contrário;
  - abaixo de 0,2 s, não fala tendência.

  O líder da classe só ouve o gap de trás. O último só ouve o gap da frente. Gap de uma volta ou mais não é falado.

### Bandeiras e corrida

- **RN-51:** Bandeiras, cada uma falada uma vez por ocorrência:
  - **Amarela no setor:** quando um setor fica amarelo, "Amarela no setor N". Quando todos voltam ao normal, "Pista limpa". Não é falada durante o safety car.
  - **Safety car / full course yellow:** no início, "Safety car na pista". Quando o jogo indica a última volta do safety car, "Safety car entra nesta volta". Na relargada, "Verde, verde, verde!".
  - **Bandeira azul** para o piloto: "Bandeira azul, deixa passar". Só volta a ser falada depois que a azul sai por pelo menos 10 s.
  - **Largada:** quando a sessão passa para bandeira verde depois da formação, "Verde, verde, verde!".
  - **Quadriculada:** quando o piloto recebe a quadriculada, "Bandeira quadriculada" e, na corrida, a posição final.
- **RN-52:** Fim de corrida:
  - **Corrida por voltas:** "Última volta!" quando o líder da corrida começa a última volta.
  - **Corrida por tempo:** "Faltam 10 minutos" e "Faltam 5 minutos" pelo tempo restante da sessão. "Última volta!" na primeira passagem do líder pela linha depois que o tempo acabou.
  - **Classificação:** "Faltam 5 minutos" e "Tempo esgotado, última volta" quando o tempo acaba com o piloto na pista.

### Pit, combustível e energia

- **RN-53:** Ao cruzar a linha, as voltas restantes de combustível são o combustível atual dividido pelo consumo médio das últimas 3 voltas válidas. Não entram as voltas com pit, com safety car ou sem tempo. Com menos de uma volta válida, não fala nada. Nos carros com energia virtual, o mesmo cálculo vale para a energia, e é falado o recurso que acaba primeiro ("Combustível para 8 voltas", "Energia para 6 voltas").
- **RN-54:** Alertas de combustível e energia:
  - com 3 voltas ou menos: "Combustível para N voltas, planeja o box" (ou "Energia...");
  - com menos de 2 voltas: "Box nesta volta";
  - na corrida, se o recurso dá para terminar a prova (voltas ou tempo restantes), fala "Combustível até o fim" (ou "Energia...") uma vez e para os alertas e a rotina até o próximo abastecimento.

  Depois de um abastecimento, a contagem e os alertas recomeçam.
- **RN-55:** Limitador:
  - ao entrar no pit lane com o limitador desligado: "Limitador!", uma vez por entrada;
  - ao sair do pit lane com o limitador ligado, depois de 3 s: "Limitador ligado".

### Interface

- **RN-56:** As mensagens de corrida faladas entram no histórico de avisos do Painel, junto com as do spotter, marcadas como de corrida e com o texto da variação tocada (por exemplo, "P5 na classe"). Mensagens descartadas (RN-42) não entram.

## 9. Critérios de aceite

Os cenários são validados com replays de telemetria (`.rsrec`) ou memória sintética do LMU, e os que dependem do jogo também pelo roteiro manual.

```gherkin
Funcionalidade: Configuração e silêncio das mensagens de corrida

  Cenário [CA-33]: Chave geral e chaves por categoria
    Dado que as mensagens de corrida estão ligadas e a categoria gaps está desligada (RN-38)
    Quando o piloto cruza a linha numa corrida
    Então ele ouve o tempo da volta e a posição
    Mas não ouve os gaps
    E ao desligar a chave geral, nenhuma mensagem de corrida toca, e a categoria gaps continua desligada ao religar

  Cenário [CA-34]: Configuração da versão anterior
    Dado um settings.json da versão anterior, sem os campos das mensagens de corrida (RN-39)
    Quando o app carrega as configurações
    Então as mensagens de corrida ficam ligadas, com todas as categorias ligadas
    E as demais configurações do arquivo são preservadas

  Cenário [CA-35]: Silêncio em replay, fora de sessão e com o app silenciado
    Dado que uma bandeira amarela acontece (RN-40)
    Quando o piloto está em replay, ou fora de sessão, ou o app está silenciado por 10 minutos
    Então nenhuma mensagem de corrida toca

Funcionalidade: Prioridade do spotter

  Cenário [CA-36]: Mensagem espera o lado livre e expira
    Dado que há um carro anunciado na esquerda (RN-42)
    Quando o piloto cruza a linha e a mensagem do tempo de volta fica pendente
    Então a mensagem não começa enquanto o lado estiver anunciado
    E toca depois do "Limpo na esquerda" se isso ocorrer até 5 s depois do evento
    E é descartada se o lado continuar anunciado por mais de 5 s

  Cenário [CA-37]: Spotter interrompe e a mensagem é descartada
    Dado que a mensagem do tempo de volta está tocando (RN-42)
    Quando um carro aparece na direita
    Então o aviso do spotter interrompe a mensagem em até 10 ms (RN-30)
    E a mensagem interrompida não volta a tocar

  Cenário [CA-38]: Pacote sem frases de corrida
    Dado que o pacote escolhido é pt-BR e não tem as chaves race.* (RN-44)
    Quando uma mensagem de corrida toca
    Então ela toca inteira com o pacote oficial pt-BR
    E o aviso do spotter continua com o pacote escolhido
    E o uso da reserva é registrado no log
    E a página Voz e idioma avisa que as mensagens de corrida usam a voz oficial pt-BR

  Cenário [CA-39]: Ordem de prioridade entre mensagens
    Dado que, na mesma passagem pela linha, há tempo de volta, gaps e "Box nesta volta" pendentes (RN-43)
    E uma bandeira amarela acontece logo depois
    Quando as mensagens tocam
    Então a ordem é: amarela, "Box nesta volta", tempo de volta, gaps

  Cenário [CA-58]: Histórico do Painel com mensagens de corrida
    Dado que o piloto ouviu "Amarela no setor 2" e a mensagem do tempo de volta foi descartada pela validade (RN-56, RN-42)
    Quando ele abre o Painel
    Então o histórico mostra "Amarela no setor 2" marcada como mensagem de corrida, junto com os avisos do spotter
    E a mensagem descartada não aparece

Funcionalidade: Números falados

  Esquema do Cenário [CA-40]: Leitura de números em pt-BR
    Dado o pacote oficial pt-BR (RN-45)
    Quando o valor <valor> é falado como <tipo>
    Então a sequência de clipes forma "<fala>"

    Exemplos:
      | tipo           | valor   | fala                     |
      | tempo de volta | 92,4 s  | 1 minuto, 32 e 4         |
      | tempo de volta | 121,0 s | 2 minutos, 1 e 0         |
      | tempo de volta | 58,7 s  | 58 e 7                   |
      | delta          | 0,3 s   | três décimos             |
      | delta          | 1,2 s   | 1 e 2                    |
      | posição        | 5       | P5                       |
      | contagem       | 2 voltas| duas voltas              |
      | contagem       | 1 minuto| um minuto                |

  Cenário [CA-41]: Leitura de números em inglês
    Dado o pacote oficial en (RN-45)
    Quando o tempo de volta 92,4 s é falado
    Então a sequência de clipes forma "1 minute, 32.4" no padrão do catálogo en

Funcionalidade: Volta e posição

  Cenário [CA-42]: Tempo de volta e delta
    Dado que a melhor volta do piloto na sessão é 1:32.1 (RN-47)
    Quando ele completa uma volta válida em 1:32.4
    Então ouve "1 minuto, 32 e 4. Três décimos mais lento"
    E quando completa a seguinte em 1:31.9, ouve "Melhor volta. 1 minuto, 31 e 9"

  Cenário [CA-43]: Volta sem tempo válido
    Dado que o piloto sai do pit (RN-47)
    Quando cruza a linha pela primeira vez depois da saída
    Então o tempo dessa volta não é falado
    E uma volta com tempo zero ou negativo também não é falada

  Cenário [CA-44]: Mudança de posição na corrida multiclasse
    Dado uma corrida com Hypercar e LMGT3, com o piloto em LMGT3 em P4 na classe (RN-48, RN-49)
    Quando ele cruza a linha em P3 na classe, depois de passar um LMGT3 e ser passado por dois Hypercar
    Então ouve "Ganhou uma posição. P3 na classe"
    E na passagem seguinte, sem mudança de posição, a posição não é falada

  Cenário [CA-45]: Posição em treino e classificação
    Dado uma sessão de classificação (RN-41)
    Quando o piloto cruza a linha e muda de posição
    Então ouve o tempo e o delta, mas não a posição nem os gaps

Funcionalidade: Gaps

  Cenário [CA-46]: Gaps com tendência
    Dado uma corrida em que, na passagem anterior, o gap para a frente era 2,0 s e para trás 1,5 s (RN-50)
    Quando o piloto cruza a linha com 1,6 s para a frente e 1,6 s para trás
    Então ouve "Carro da frente a 1 e 6, ganhando" e "Carro de trás a 1 e 6", sem tendência para o de trás

  Cenário [CA-47]: Líder, último e retardatário
    Dado que o piloto é o líder da classe (RN-50)
    Quando cruza a linha
    Então ouve só o gap de trás
    E se o carro de trás está a uma volta ou mais, nenhum gap é falado

Funcionalidade: Bandeiras e corrida

  Cenário [CA-48]: Amarela no setor e pista limpa
    Dado uma corrida em bandeira verde (RN-51)
    Quando o setor 2 fica amarelo e, depois, todos os setores voltam ao normal
    Então o piloto ouve "Amarela no setor 2" uma vez e, depois, "Pista limpa"
    E um setor que fica amarelo por um só frame não gera mensagem (RN-37)

  Cenário [CA-49]: Safety car do início à relargada
    Dado uma corrida em bandeira verde (RN-51)
    Quando entra o full course yellow, o jogo indica a última volta dele e a corrida relarga
    Então o piloto ouve, na ordem, "Safety car na pista", "Safety car entra nesta volta" e "Verde, verde, verde!"
    E nenhuma amarela de setor é falada durante o período

  Cenário [CA-50]: Bandeira azul uma vez por ocorrência
    Dado que o piloto recebe a bandeira azul (RN-51)
    Quando a azul continua por 20 s, sai por 5 s e volta
    Então "Bandeira azul, deixa passar" é falado uma vez só
    E é falado de novo se a azul voltar depois de 10 s ou mais sem ela

  Cenário [CA-51]: Largada, última volta e quadriculada numa corrida por voltas
    Dado uma corrida de 10 voltas com formação (RN-51, RN-52)
    Quando a corrida larga, o líder começa a volta 10 e o piloto recebe a quadriculada em P6
    Então o piloto ouve "Verde, verde, verde!", depois "Última volta!" e, no fim, "Bandeira quadriculada. P6"
    E nada é falado na volta de formação, além do limitador

  Cenário [CA-52]: Tempo restante numa corrida por tempo
    Dado uma corrida de 30 minutos (RN-52)
    Quando faltam 10 e 5 minutos e, depois, o tempo acaba e o líder cruza a linha
    Então o piloto ouve "Faltam 10 minutos", "Faltam 5 minutos" e "Última volta!"

Funcionalidade: Pit, combustível e energia

  Cenário [CA-53]: Voltas restantes de combustível
    Dado que o piloto completou 3 voltas válidas consumindo 2,5 L por volta, com 20 L no tanque (RN-53)
    Quando cruza a linha
    Então ouve "Combustível para 8 voltas"
    E antes de completar a primeira volta válida da sessão, nada é falado sobre combustível

  Cenário [CA-54]: Energia virtual acaba primeiro
    Dado um Hypercar com energia para 6 voltas e combustível para 9 (RN-53)
    Quando cruza a linha
    Então ouve "Energia para 6 voltas" e não fala o combustível

  Cenário [CA-55]: Alertas e box nesta volta
    Dado uma corrida com mais voltas restantes do que o combustível permite (RN-54)
    Quando o combustível cai para 3 voltas e, depois, para menos de 2
    Então o piloto ouve "Combustível para 3 voltas, planeja o box" e, depois, "Box nesta volta"
    E depois de abastecer, a contagem recomeça sem alerta

  Cenário [CA-56]: Combustível até o fim
    Dado uma corrida em que o combustível passa a ser suficiente para as voltas restantes (RN-54)
    Quando o piloto cruza a linha
    Então ouve "Combustível até o fim" uma vez
    E nas passagens seguintes não ouve mais combustível de rotina nem alertas

  Cenário [CA-57]: Limitador
    Dado que o piloto entra no pit lane com o limitador desligado (RN-55)
    Então ouve "Limitador!" uma vez
    E ao sair do pit lane com o limitador ainda ligado, depois de 3 s, ouve "Limitador ligado"
```

## 11. Integrações e dados

### 11.1. Sistemas envolvidos

| Sistema | Integração |
|---|---|
| Le Mans Ultimate | Memória compartilhada `LMU_Data`, já lida pelo adaptador (`docs/telemetry/lmu.md`); passam a ser usados também os campos de scoring e de combustível |
| PackTool e Piper | Geração dos clipes das frases `race.*` e dos números nos pacotes oficiais |

### 11.2. Dados consumidos

Do `LMU_Data` (nomes do SDK da Studio 397; o mapeamento exato vai para `docs/telemetry/lmu.md`):
- **Sessão:** tipo de sessão, fase do jogo (formação, verde, full course yellow, sessão encerrada), estado do safety car, bandeira por setor, tempo atual e final, voltas máximas, luzes de largada.
- **Carro do jogador e rivais (scoring):** posição, classe, voltas completas, última e melhor volta, tempo atrás do próximo e do líder (em tempo e voltas), no pit, bandeira do carro (azul), status de chegada.
- **Carro do jogador (telemetria):** combustível e capacidade, energia virtual quando existir, limitador.

### 11.3. Dados produzidos / persistidos

- `settings.json`: chave geral e chaves por categoria (RN-38, RN-39).
- Catálogo de frases: novas chaves `race.*` e as de números.
- Pacotes oficiais Faber e Joe: novos clipes.
- Log local: uso de reserva de pacote (RN-44).
- Nenhum dado sai da máquina.

## 12. Diagrama de estados

Ciclo de uma mensagem de corrida (RN-42 e RN-43):

```mermaid
stateDiagram-v2
    [*] --> Pendente: evento detectado, categoria ligada
    Pendente --> Pendente: substituída por mensagem nova do mesmo tipo
    Pendente --> Tocando: spotter livre e maior prioridade
    Pendente --> Descartada: validade de 5 s expirou
    Tocando --> Concluída: fim do áudio
    Tocando --> Descartada: spotter interrompe
    Concluída --> [*]
    Descartada --> [*]
```

## 13. Arquitetura técnica

```mermaid
flowchart LR
    LMU[(LMU_Data)] --> AD[Adaptador LMU]
    AD --> SP[Spotter: caminho crítico]
    AD --> RM[Detector de eventos de corrida]
    RM --> FQ[Fila de mensagens de corrida: prioridade e validade]
    SP --> MX[Mixer]
    FQ -->|só com o spotter livre| MX
    NR[Leitor de números] --> FQ
    PK[Pacote de voz: race.* e números] --> FQ
```

O detector e o agendador rodam na thread de telemetria, depois do spotter, e a mensagem entra no mixer como uma fala de vários clipes (ADR-009).

## 14. Restrições e premissas

- **Restrição:** só o Le Mans Ultimate.
- **Restrição:** só vozes com licença que permita redistribuição (CC0), e nenhum áudio do jogo.
- **Restrição:** zero alocação por frame no caminho da telemetria e p99 do spotter mantido (RN-30, RN-34).
- **Premissa:** os campos de scoring, combustível, energia virtual e limitador do `LMU_Data` são atualizados durante a sessão como o SDK documenta. Isso precisa ser confirmado no jogo, como foi feito com os campos do spotter.

## 15. Riscos e dependências

| Tipo | Descrição | Mitigação / Plano |
|------|-----------|-------------------|
| Risco | Falar demais e cansar o piloto | Chaves por categoria (RN-38), regras por sessão (RN-41), descarte de mensagem velha (RN-42) |
| Risco | Mensagem de corrida atrapalhar o spotter | Prioridade absoluta do spotter e validade (RN-42); p99 medido com as mensagens ligadas |
| Risco | Frase dinâmica soar picotada (clipes concatenados) | Clipes gerados na mesma voz e normalização (RN-18); ouvir pelo PackTool antes de fechar os pacotes |
| Risco | Campo do LMU com semântica diferente da esperada (ex.: estado do safety car, energia virtual) | Gravação `.rsrec` de corrida real com safety car antes de fechar as regras; roteiro manual |
| Risco | Consumo médio errado em corrida com safety car ou pit | RN-53 exclui essas voltas; cenário CA-53 |
| Dependência | Decisão de arquitetura sobre o detector e a montagem das frases (ADR-005 só cobre frase fixa) | Resolvida na ADR-009 |
| Dependência | Gravações de telemetria de corrida no LMU (multiclasse, safety car, corrida por tempo) | Mantenedor grava com o `rsrecorder` |

## 16. Questões em aberto

- [x] Arquitetura: onde o detector roda e como a frase dinâmica entra no mixer sem alocar. Decidido na ADR-009 (thread de telemetria, fala de vários clipes no mixer). — *responsável: Alexsir-Wolf*
- [ ] Validade de 5 s (RN-42) e limiares de 0,2 s (RN-50) e de 3 voltas (RN-54): confirmar ou ajustar depois do primeiro teste no jogo. — *responsável: Alexsir-Wolf*
- [x] Interface: página nova "Corrida" na navegação, histórico no Painel e aviso em Voz e idioma. Decidido na SPEC-UI-002. — *responsável: Alexsir-Wolf*

## 17. Referências

- Ideia original: `docs/backlog.md` (PRD-002)
- PRD do spotter: `docs/prds/PRD-001-spotter-por-voz.md`
- Arquitetura: `docs/architecture/proposta-arquitetural.md` (ADR-002, ADR-005)
- Telemetria do LMU: `docs/telemetry/lmu.md`
- Referência de eventos (só os nomes): pacote de comentários do LMU, `Installed/Commentary/.../CommentaryEnglish-USA.mas`
