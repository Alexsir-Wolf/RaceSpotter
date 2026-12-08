# Plano de Execução: Mensagens de corrida por voz

**PRD de referência:** [docs/prds/PRD-002-mensagens-de-corrida.md](../prds/PRD-002-mensagens-de-corrida.md)
**SPEC-UI de referência:** [docs/prototype/SPEC-UI-002-mensagens-de-corrida.md](../prototype/SPEC-UI-002-mensagens-de-corrida.md)
**Cliente/Produto:** RaceSpotter (open source, MIT)
**Stack:**
- .NET 10 NativeAOT (C#), Avalonia 12 (interface em código), WASAPI própria, Concentus (Opus)
- testes com xUnit v3 na Microsoft.Testing.Platform e BenchmarkDotNet

**Autor:** Alexsir-Wolf
**Data:** 2026-12-08
**Status:** Rascunho

> As tarefas deste plano são citadas como `T-XX do PLAN-002` fora dele. As branches seguem `task/PLAN-002-T-XX`, e o `check_commit` roda com `--plan docs/plans/PLAN-002-mensagens-de-corrida.md`.

---

## 1. Resumo executivo

O plano entrega as mensagens de corrida do PRD-002 no Le Mans Ultimate, seguindo a ADR-009:
- **Fundação (horizontal):** o `RaceFrame` preenchido pelo adaptador do LMU e gravado no `.rsrec`, a fala composta no mixer, o leitor de números e as chaves `race.*` nos pacotes oficiais.
- **Primeira fatia vertical:** o tempo de volta ponta a ponta, do frame ao som. Ela leva junto o detector, o agendador e o uso da fala composta.
- **Fatias seguintes:** prioridade e validade, configurações, voz de reserva e uma fatia por grupo de mensagens (posição, gaps, bandeiras, safety car, fim de corrida, combustível, alertas e limitador).
- **Interface:** a página Corrida e o histórico do Painel.
- **Fechamento:** validação no jogo, com gravações reais e medição de desempenho.

## 2. Estratégia de entrega

**Modelo de entrega:** incremental, atrás da chave geral. Até a fatia de configurações (T-07), as mensagens ficam desligadas por padrão no código, para nenhuma release intermediária falar sem o usuário poder desligar. A partir da T-07, o padrão é o do PRD (tudo ligado, RN-39). A release que anuncia a funcionalidade só sai depois da T-19.

**Critério geral de "pronto":** todos os `CA-33` a `CA-58` verdes; os que dependem do jogo, também pelo roteiro manual numa corrida multiclasse do LMU com safety car.

**Prontidão específica:**
- Os testes de zero alocação do spotter continuam verdes, e o detector e o agendador entram no `AllocationGuardTests` (RN-34).
- O p99 do `audioprobe` continua ≤ 30 ms com as mensagens ligadas (RN-30).
- Os pacotes oficiais Faber e Joe cobrem 100% das chaves `race.*` e de números (RN-46).

## 3. Premissas e decisões

> ⚠️ **Premissa:** a validação no jogo (T-19) e as gravações reais do LMU dependem de o app rodar na máquina de referência, o que exige a assinatura de código (T-28 do PLAN-001), ou de outra máquina com o LMU. Até lá, as fatias são validadas com memória sintética e com `.rsrec` montados nos testes.
> ⚠️ **Premissa:** os pacotes oficiais são regenerados com o PackTool e o Piper onde eles puderem rodar (CI ou outra máquina), porque o Controle de Aplicativo desta máquina bloqueia binários sem assinatura.
> ⚠️ **Premissa:** a validade de 5 s (RN-42), o limiar de 0,2 s (RN-50) e o alerta de 3 voltas (RN-54) ficam como constantes nomeadas, fáceis de ajustar depois do primeiro teste no jogo (questão em aberto do PRD-002).
> ⚠️ **Premissa:** a semântica dos campos do LMU (estado do safety car, bandeira azul, energia virtual) segue o que o SDK documenta. Divergências encontradas na T-19 voltam como ajuste nas fatias afetadas.

- **Decisão:** detector e agendador na thread de telemetria, depois do spotter; fala composta no mixer — *referência: ADR-009*
- **Decisão:** zero alocação no caminho da telemetria — *referência: ADR-002*
- **Decisão:** um adaptador por jogo; o `RaceFrame` é genérico — *referência: ADR-003, ADR-009*
- **Decisão:** voz pré-gerada em `.rspack`; frase dinâmica por concatenação de clipes — *referência: ADR-005, ADR-009*
- **Decisão:** interface Avalonia em código — *referência: ADR-006*

## 4. Mapa de dependências

```mermaid
graph TD
    T01[T-01 RaceFrame e rsrec v2] --> T05[T-05 Tempo de volta]
    T02[T-02 Fala composta no mixer] --> T05
    T03[T-03 Leitor de números] --> T04[T-04 Chaves race.* e pacotes]
    T04 --> T05
    T05 --> T06[T-06 Prioridade e validade]
    T05 --> T07[T-07 Configurações e sessões]
    T05 --> T08[T-08 Voz de reserva]
    T06 --> T09[T-09 Posição e multiclasse]
    T07 --> T09
    T09 --> T10[T-10 Gaps]
    T06 --> T11[T-11 Amarela e azul]
    T07 --> T11
    T11 --> T12[T-12 Safety car]
    T11 --> T13[T-13 Largada e fim]
    T06 --> T14[T-14 Combustível e energia]
    T07 --> T14
    T14 --> T15[T-15 Alertas]
    T07 --> T16[T-16 Limitador]
    T07 --> T17[T-17 Página Corrida]
    T06 --> T18[T-18 Histórico do Painel]
    T10 --> T19[T-19 Validação no jogo]
    T12 --> T19
    T13 --> T19
    T15 --> T19
    T16 --> T19
    T17 --> T19
    T18 --> T19
    T08 --> T19
```

## 5. Fases

### Fase 1: Fundação

**Objetivo da fase:** os dados de corrida chegam ao Core, o mixer toca uma fala de vários clipes e os pacotes oficiais têm as frases e os números.

**Critério de conclusão da fase:** um teste toca, pelo mixer, uma fala composta montada pelo leitor de números com clipes do pacote oficial, e o `RaceFrame` do LMU é preenchido sem alocar.

---

#### T-01 — RaceFrame no Core, preenchido pelo LMU e gravado no rsrec

- **Status:** Pendente
- **Complexidade:** Alta
- **Depende de:** nenhuma
- **Implementa:** RN-37
- **Valida:**
- **Decisões base:** ADR-002, ADR-003, ADR-009
- **Portas de mão única:** formato `.rsrec` versão 2 (com o `RaceFrame`), mantendo a leitura da versão 1

**Descrição:**
Fundação horizontal: nenhuma mensagem ainda, mas toda fatia depende destes dados. O que cobre:
- `RaceFrame` pré-alocado no Core (sessão, jogador e carros), sem `string`; a classe vira um id inteiro por sessão;
- o `LmuMapper` preenche o `RaceFrame` a partir dos campos de scoring e de telemetria já presentes no `LmuLayout`, só quando o scoring muda;
- o `.rsrec` passa à versão 2, gravando o `RaceFrame` junto do `TelemetryFrame`; a versão 1 continua lida, com o `RaceFrame` vazio;
- `docs/telemetry/lmu.md` ganha a tabela dos campos de corrida e as conversões.

**Critério de aceite (testável):**
- Memória sintética com valores conhecidos de sessão, voltas, posição, classe, gaps, bandeiras, combustível, energia e limitador sai igual no `RaceFrame`.
- O `Read` do LMU continua com 0 B por frame em todos os caminhos.
- Um `.rsrec` versão 1 da suíte atual continua tocando nos replays.

**Testes a escrever:**
- *Unit:* mapeamento de cada campo do `RaceFrame` com memória sintética (`LmuMapperTests`); id de classe estável na sessão.
- *Alocação:* `Read_nao_aloca_memoria` cobrindo o preenchimento do `RaceFrame`, registrado no `AllocationGuardTests`.
- *Integration:* gravar e ler um `.rsrec` v2; ler um v1.

**Riscos / pontos de atenção:**
- Offsets novos dos campos agrupados (`Doubles1`, `Bytes2`, `Floats2`) precisam ser conferidos contra os headers, como os do spotter (`LmuLayoutTests`).

---

#### T-02 — Fala composta no mixer, descartada inteira na interrupção

- **Status:** Pendente
- **Complexidade:** Alta
- **Depende de:** nenhuma
- **Implementa:** RN-42
- **Valida:** CA-37
- **Decisões base:** ADR-004, ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Fatia do mixer: a fala composta (`Utterance`) com até 16 clipes, vinda de um pool pré-alocado e passada pela `SpscQueue` como índice. Os clipes tocam em sequência, sem bipe entre eles. Um aviso do spotter descarta a fala composta em andamento e as que estão na fila; as falas normais de um clipe (RN-16) seguem como hoje.

**Critério de aceite (testável):**
- Uma fala de 3 clipes toca os três em ordem, com um só bipe de abertura.
- Um aviso do spotter no meio do segundo clipe corta em até 10 ms (fade atual) e nenhum clipe restante toca depois do aviso.
- O teste de voz (fala normal) na fila continua tocando depois do aviso, como hoje.
- `Render` e o enfileiramento da fala composta não alocam.

**Testes a escrever:**
- *Unit:* sequência, interrupção com descarte, fala composta na fila descartada, fala normal preservada (CA-37).
- *Alocação:* render com fala composta e interrupção, no `AllocationGuardTests`.
- *Benchmark:* render com fala composta, ao lado do benchmark atual do mixer.

---

#### T-03 — Leitor de números em pt-BR e en

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** nenhuma
- **Implementa:** RN-45
- **Valida:** CA-40, CA-41
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Leitor de números no `Localization`, um por idioma, que escreve num `Span` do chamador a sequência de ids de frase para: tempo de volta, delta e gap, posição ("P" + número), contagens de voltas e minutos. Em pt-BR, com a forma feminina dos terminados em 1 e 2 e os números de 0 a 99 como clipe inteiro. Os ids vêm de uma tabela de chaves fixa (`num.*`, `unit.*`), resolvida para clipes ao carregar o pacote.

**Critério de aceite (testável):**
- Todos os exemplos do CA-40 produzem a sequência de chaves esperada.
- O exemplo do CA-41 em en produz a sequência esperada.
- A leitura não aloca.

**Testes a escrever:**
- *Unit:* teoria com os exemplos do CA-40 e casos de borda (0,05 s, 59,9 s, 60,0 s, posição 100 a 104, 21 e 22 voltas) (CA-40, CA-41).
- *Alocação:* leitura de cada tipo no `AllocationGuardTests`.

---

#### T-04 — Chaves race.* e de números no catálogo e nos pacotes oficiais

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-03
- **Implementa:** RN-44, RN-46
- **Valida:**
- **Decisões base:** ADR-005, ADR-009
- **Portas de mão única:** contrato público — chaves `race.*`, `num.*` e `unit.*` do catálogo de frases, que os pacotes da comunidade passam a usar

**Descrição:**
Fundação de voz: as frases de todas as mensagens do PRD-002 e os clipes de números entram no `catalog/spotter.json` (ou num catálogo próprio de corrida, se o PackTool já suportar mais de um), em pt-BR e en, com variações nas frases fixas. O PackTool gera o roteiro e o áudio; os pacotes Faber e Joe são regenerados e validados. O guia de gravação (`docs/voice-packs/`) ganha as chaves novas.

**Critério de aceite (testável):**
- `packtool validate` aprova Faber e Joe com 100% das chaves `race.*`, `num.*` e `unit.*`.
- O carregamento do pacote resolve todos os ids da T-03 para clipes.

**Testes a escrever:**
- *Unit:* toda chave usada pelo leitor de números e pelas mensagens existe no catálogo nos dois idiomas; paridade pt-BR e en.
- *Manual:* ouvir pelo PackTool uma amostra de frases montadas (tempo de volta, gap, posição) nas duas vozes.

**Riscos / pontos de atenção:**
- Frase concatenada pode soar picotada (ADR-009). Ajustar silêncio inicial e final dos clipes de números antes de fechar os pacotes.
- O PackTool e o Piper podem não rodar nesta máquina (premissa).

---

### Fase 2: Primeira fatia e regras gerais

**Objetivo da fase:** uma mensagem real (tempo de volta) toca ponta a ponta, com prioridade, configurações e voz de reserva.

**Critério de conclusão da fase:** num replay, o tempo de volta é falado ao cruzar a linha, espera o lado livre, respeita as chaves e usa a voz oficial quando o pacote não tem as frases.

---

#### T-05 — Fatia do tempo de volta, do frame ao som

- **Status:** Pendente
- **Complexidade:** Alta
- **Depende de:** T-01, T-02, T-04
- **Implementa:** RN-37, RN-45, RN-47
- **Valida:** CA-42, CA-43
- **Decisões base:** ADR-002, ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Primeira fatia vertical, e a mais cara: leva o mínimo do detector, do agendador e da integração no `TelemetryPump`/`SpotterService`. O que cobre:
- `RaceEventDetector` no Core, com o evento de volta completa (melhor volta, delta, volta inválida, volta de saída do pit, debounce de um frame);
- `RaceMessageScheduler` no Runtime, por enquanto só "toca quando o mixer está livre e nenhum lado está anunciado";
- montagem da fala composta com o leitor de números e os clipes do pacote;
- chave interna ligada só nos testes até a T-07 (estratégia de entrega).

**Critério de aceite (testável):**
- Num replay sintético, a volta de 1:32.4 com melhor de 1:32.1 gera a sequência de "1 minuto, 32 e 4. Três décimos mais lento", e a volta de 1:31.9 gera "Melhor volta. 1 minuto, 31 e 9".
- Volta de saída do pit e volta com tempo zero ou negativo não geram mensagem.
- O frame do spotter não muda: o aviso do mesmo frame é enfileirado antes da detecção.
- Detector e agendador não alocam por frame.

**Testes a escrever:**
- *Unit:* detector com sequências de `RaceFrame` (CA-42, CA-43); delta "no mesmo tempo" até 0,05 s.
- *Integration:* replay `.rsrec` montado no teste, do `RaceFrame` à fala composta enfileirada no mixer.
- *Alocação:* detector e agendador no `AllocationGuardTests`.

---

#### T-06 — Fatia de prioridade, validade e ordem das mensagens

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-05
- **Implementa:** RN-42, RN-43
- **Valida:** CA-36, CA-39
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
O agendador ganha a regra completa: array fixo de pendentes, prioridade por tipo (RN-43), validade de 5 s a partir do evento, substituição da pendente do mesmo tipo e espera enquanto um lado está anunciado. Mensagem interrompida não volta (já garantido pela T-02).

**Critério de aceite (testável):**
- Com lado anunciado, a mensagem espera; toca depois do "livre" se ainda estiver na validade; é descartada depois de 5 s.
- Amarela, "Box nesta volta", tempo de volta e gaps pendentes juntos tocam nessa ordem.
- Duas mensagens do mesmo tipo pendentes viram uma, a mais nova.

**Testes a escrever:**
- *Unit:* agendador com relógio injetado e estado do spotter falso (CA-36, CA-39); validade no limite (4,99 s e 5,01 s).

---

#### T-07 — Fatia de configurações, silêncio e regras por sessão

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-05
- **Implementa:** RN-38, RN-39, RN-40, RN-41
- **Valida:** CA-34, CA-35, CA-45
- **Decisões base:** ADR-006, ADR-009
- **Portas de mão única:** schema — novo formato do `settings.json` (campos das mensagens de corrida), com migração do formato atual no `Load()`

**Descrição:**
Campos de chave geral e por categoria no `AppSettings`, globais (fora do perfil por jogo), com migração do formato atual e padrão tudo ligado. Snapshot imutável lido pela thread de telemetria por `Volatile` (ADR-009). O agendador passa a filtrar por categoria, pelo silêncio geral (desligado, silenciado, fora de sessão, replay) e pela tabela de sessões da RN-41. A chave interna da T-05 sai.

**Critério de aceite (testável):**
- Um `settings.json` do formato atual carrega com as mensagens ligadas e o resto preservado.
- Com o app silenciado, em replay ou fora de sessão, nenhuma mensagem é agendada.
- Na classificação, posição e gaps não são agendados; tempo e delta, sim.
- A chave geral desligada não altera a escolha das categorias.

**Testes a escrever:**
- *Unit:* migração com um arquivo do formato anterior (CA-34); filtro por silêncio nos dois valores de cada condição (CA-35); tabela de sessões (CA-45); chave geral e categorias, cada operando isolado.

---

#### T-08 — Fatia da voz de reserva das mensagens de corrida

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-05
- **Implementa:** RN-44
- **Valida:** CA-38
- **Decisões base:** ADR-005, ADR-009
- **Telas:** UI-05 (vozReservaCorrida)
- **Portas de mão única:** nenhuma

**Descrição:**
Ao carregar o pacote, decidir a tabela das mensagens de corrida: o pacote escolhido se cobrir todas as chaves `race.*`, `num.*` e `unit.*`; senão, o pacote oficial do mesmo idioma, carregado junto. O uso da reserva vai para o log, e a página Voz e idioma mostra o aviso da `UI-05.vozReservaCorrida`. Texto novo em pt-BR e en via `UiText`.

**Critério de aceite (testável):**
- Pacote pt-BR sem as chaves de corrida: a mensagem inteira usa clipes do Faber, e o spotter continua no pacote escolhido.
- Pacote com todas as chaves: nenhuma reserva.
- O aviso aparece na página Voz e idioma só no primeiro caso.

**Testes a escrever:**
- *Unit:* resolução da tabela com pacote completo, sem nenhuma chave e com uma chave faltando (CA-38); decisão do aviso extraída para o Runtime.
- *Manual:* item novo no roteiro (`docs/testes/manual.md`) com um pacote sem as frases de corrida.

**Riscos / pontos de atenção:**
- Carregar o pacote oficial junto aumenta a memória; medir na T-19 contra o RN-33.

---

### Fase 3: Mensagens por categoria

**Objetivo da fase:** todas as mensagens do PRD-002 detectadas e faladas.

**Critério de conclusão da fase:** os cenários CA-44 e CA-46 a CA-57 verdes em replay.

---

#### T-09 — Fatia de posição e corrida multiclasse

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-06, T-07
- **Implementa:** RN-48, RN-49
- **Valida:** CA-44
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: posição na classe (ordem do `Place` entre os carros da mesma classe) quando há mais de uma classe; posição geral senão. Fala na primeira passagem da corrida e quando a posição muda ("Ganhou uma posição. P3 na classe").

**Critério de aceite (testável):**
- O exemplo do CA-44 (LMGT3 passando um LMGT3 e passado por dois Hypercar) fala "Ganhou uma posição. P3 na classe".
- Sem mudança, a posição não é falada; na corrida de classe única, não aparece "na classe".

**Testes a escrever:**
- *Unit:* posição na classe e mudança, multiclasse e classe única (CA-44).

---

#### T-10 — Fatia de gaps com tendência

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-09
- **Implementa:** RN-50
- **Valida:** CA-46, CA-47
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Gap para frente e para trás na mesma classe, pela diferença dos tempos atrás do líder, com tendência pela variação desde a passagem anterior (limiar de 0,2 s). Líder só ouve o de trás; último, só o da frente; gap de uma volta ou mais não é falado.

**Critério de aceite (testável):**
- Os valores do CA-46 geram "ganhando" para a frente e nenhuma tendência para trás.
- Líder da classe ouve só o gap de trás; com o de trás a uma volta, nenhum gap.

**Testes a escrever:**
- *Unit:* gaps e tendência no limiar (0,19 s e 0,2 s) (CA-46); líder, último e retardatário (CA-47).

---

#### T-11 — Fatia de amarela no setor, pista limpa e bandeira azul

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-06, T-07
- **Implementa:** RN-51
- **Valida:** CA-48, CA-50
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: amarela por setor e "Pista limpa" quando todos voltam ao normal (fora do safety car); bandeira azul do carro do jogador, uma vez por ocorrência, rearmada depois de 10 s sem azul.

**Critério de aceite (testável):**
- "Amarela no setor 2" uma vez e "Pista limpa" depois; amarela de um frame não gera mensagem.
- Azul contínua por 20 s, fora por 5 s e de volta: uma mensagem só; fora por 10 s ou mais: nova mensagem.

**Testes a escrever:**
- *Unit:* sequências de bandeira por setor (CA-48) e de azul com relógio injetado (CA-50).

---

#### T-12 — Fatia do safety car

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-11
- **Implementa:** RN-51
- **Valida:** CA-49
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: início do full course yellow, última volta do safety car e relargada, pela fase do jogo e pelo estado da amarela geral do LMU. Amarelas de setor ficam mudas durante o período.

**Critério de aceite (testável):**
- A sequência do CA-49 fala, na ordem, "Safety car na pista", "Safety car entra nesta volta" e "Verde, verde, verde!".
- Nenhuma amarela de setor é falada no período.

**Testes a escrever:**
- *Unit:* transições de fase e de estado da amarela geral (CA-49).

**Riscos / pontos de atenção:**
- A semântica dos estados da amarela geral do LMU precisa ser conferida no jogo (T-19).

---

#### T-13 — Fatia de largada, última volta, tempo restante e quadriculada

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-11
- **Implementa:** RN-51, RN-52
- **Valida:** CA-51, CA-52
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: largada (verde depois da formação), "Última volta!" pelo líder (por voltas e por tempo), "Faltam 10/5 minutos" (corrida por tempo e classificação), "Tempo esgotado, última volta" na classificação e "Bandeira quadriculada" com a posição final na corrida. Volta de formação em silêncio, menos o limitador.

**Critério de aceite (testável):**
- Corrida de 10 voltas: "Verde, verde, verde!", "Última volta!" quando o líder começa a volta 10 e "Bandeira quadriculada. P6".
- Corrida de 30 minutos: "Faltam 10 minutos", "Faltam 5 minutos" e "Última volta!" na primeira passagem do líder depois do tempo.

**Testes a escrever:**
- *Unit:* corrida por voltas (CA-51), por tempo (CA-52) e classificação.

---

#### T-14 — Fatia de combustível e energia virtual

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-06, T-07
- **Implementa:** RN-53
- **Valida:** CA-53, CA-54
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: consumo médio das últimas 3 voltas válidas (sem pit, sem safety car, com tempo), em buffer fixo; voltas restantes de combustível e de energia virtual, falando o recurso que acaba primeiro. Sem volta válida, nada.

**Critério de aceite (testável):**
- 20 L com 2,5 L por volta em 3 voltas válidas: "Combustível para 8 voltas".
- Energia para 6 e combustível para 9: "Energia para 6 voltas".
- Antes da primeira volta válida, nada; voltas com pit ou safety car não entram na média.

**Testes a escrever:**
- *Unit:* média e exclusões (CA-53); recurso que acaba primeiro (CA-54); carro sem energia virtual.

---

#### T-15 — Fatia dos alertas de combustível, box nesta volta e até o fim

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-14
- **Implementa:** RN-54
- **Valida:** CA-55, CA-56
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Alertas com 3 voltas ou menos e "Box nesta volta" com menos de 2, na prioridade de alerta de pit (RN-43). "Combustível até o fim" uma vez quando o recurso dá para terminar (voltas ou tempo restantes), parando rotina e alertas até o próximo abastecimento. Abastecimento recomeça a contagem.

**Critério de aceite (testável):**
- As sequências do CA-55 e do CA-56 geram as mensagens na ordem esperada.
- Depois do abastecimento, nenhum alerta até cair de novo para 3 voltas.

**Testes a escrever:**
- *Unit:* alertas (CA-55), até o fim por voltas e por tempo (CA-56), abastecimento.

---

#### T-16 — Fatia do limitador

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** T-07
- **Implementa:** RN-55
- **Valida:** CA-57
- **Decisões base:** ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Detector: "Limitador!" ao entrar no pit lane com o limitador desligado, uma vez por entrada; "Limitador ligado" 3 s depois de sair do pit lane com ele ligado. Fala também na volta de formação (RN-41).

**Critério de aceite (testável):**
- Entrada sem limitador: uma mensagem; entrada com limitador: nenhuma.
- Saída com limitador ligado por 3 s: "Limitador ligado"; desligado antes de 3 s: nada.

**Testes a escrever:**
- *Unit:* entrada e saída nos dois valores do limitador (CA-57), com relógio injetado.

---

### Fase 4: Interface

**Objetivo da fase:** o piloto liga e desliga as mensagens e vê o que foi falado.

**Critério de conclusão da fase:** UI-07 e `UI-02.historicoCorrida` implementadas conforme a SPEC-UI-002.

---

#### T-17 — Fatia da página Corrida

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** T-07
- **Implementa:** RN-38
- **Valida:** CA-33
- **Decisões base:** ADR-006
- **Telas:** UI-07 (default, geralDesligado, migrado)
- **Portas de mão única:** nenhuma

**Descrição:**
Página "Corrida" na navegação lateral, entre Spotter e Voz e idioma, com o cartão da chave geral e o das quatro categorias (textos da SPEC-UI-002 em pt-BR e en). Com a geral desligada, as categorias ficam desabilitadas. Se o `ToggleRow` ainda não tiver estado desabilitado, ele ganha aqui. A decisão de habilitar as categorias sai para o Runtime (`SettingsPageState` ou similar).

**Critério de aceite (testável):**
- Desligar a categoria gaps e cruzar a linha num replay: tempo e posição falados, gaps não.
- Desligar e religar a geral preserva a escolha das categorias.

**Testes a escrever:**
- *Unit:* estado de habilitação das categorias no Runtime, nos dois valores da geral (CA-33).
- *Manual:* item novo no roteiro (`docs/testes/manual.md`) para a página Corrida.

---

#### T-18 — Fatia do histórico do Painel com as mensagens de corrida

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-06
- **Implementa:** RN-56
- **Valida:** CA-58
- **Decisões base:** ADR-002, ADR-009
- **Telas:** UI-02 (historicoCorrida)
- **Portas de mão única:** nenhuma

**Descrição:**
Mensagens faladas entram no histórico junto com as do spotter (struct com tipo e valores, sem `string` na thread de telemetria). A UI monta o texto a partir do tipo e dos valores, com a marca de corrida e a cor de destaque da paleta. Descartadas não entram. A cor escolhida é registrada na SPEC-UI-002 (lacuna 2).

**Critério de aceite (testável):**
- Mensagem tocada aparece com a marca de corrida; descartada pela validade não aparece.
- O histórico continua com até 6 itens no total.
- Registrar a mensagem no histórico não aloca na thread de telemetria.

**Testes a escrever:**
- *Unit:* histórico com mensagens tocadas e descartadas; texto montado a partir do tipo e dos valores nos dois idiomas (CA-58).
- *Alocação:* registro no histórico dentro do teste de alocação do agendador.

---

### Fase 5: Validação no jogo

**Objetivo da fase:** confirmar no LMU o que os testes simulam.

**Critério de conclusão da fase:** roteiro manual das mensagens aprovado e metas de desempenho mantidas com as mensagens ligadas.

---

#### T-19 — Validação no LMU, gravações reais e medição

- **Status:** Pendente
- **Complexidade:** Alta
- **Depende de:** T-08, T-10, T-12, T-13, T-15, T-16, T-17, T-18
- **Implementa:** RN-30, RN-34
- **Valida:**
- **Decisões base:** ADR-002, ADR-009
- **Portas de mão única:** nenhuma

**Descrição:**
Com o app rodando no LMU (exige a assinatura do PLAN-001 ou outra máquina; ver premissas):
- gravar `.rsrec` v2 de uma corrida multiclasse com safety car, de uma corrida por tempo e de uma classificação, e incluí-los nos replays da CI;
- rodar o roteiro manual das mensagens (`docs/testes/manual.md`), um item por grupo de mensagens;
- medir o p99 do `audioprobe` e a memória com as mensagens ligadas e com o pacote oficial carregado como reserva;
- ajustar constantes (validade, limiares) e semântica de campos que divergirem, voltando às fatias afetadas se preciso;
- conferir no jogo a passagem de amarela geral, safety car e energia virtual e atualizar `docs/telemetry/lmu.md`.

**Critério de aceite (testável):**
- Roteiro manual das mensagens aprovado.
- p99 ≤ 30 ms e 0 B por frame com as mensagens ligadas.
- Replays reais na CI reproduzem as mensagens esperadas.

**Testes a escrever:**
- *Integration:* replays `.rsrec` reais com as mensagens esperadas.
- *Manual:* roteiro das mensagens de corrida e medição (`docs/testes/desempenho.md`).

## 6. Testes transversais

- [ ] **Regressão do spotter:** a suíte e os replays do PRD-001 continuam verdes com as mensagens ligadas em todas as fatias.
- [ ] **Paridade de textos:** `UiText` e catálogo de frases com pt-BR e en para tudo que for novo.
- [ ] **Guarda de alocação:** detector, agendador, leitor de números e fala composta registrados no `AllocationGuardTests`.

## 7. Rollback e contingência

- **`settings.json` (T-07):** a migração só acrescenta campos. Uma versão anterior do app ignora os campos novos; não há perda de dados.
- **`.rsrec` v2 (T-01):** a leitura da v1 continua. Uma versão anterior do app não lê a v2, o que só afeta testes e gravações.
- **Desligar a funcionalidade:** a chave geral desliga tudo sem nova release.

## 8. Pontos de validação humana

- [ ] Depois de **T-04**: ouvir as frases montadas nas vozes Faber e Joe antes de fechar os pacotes.
- [ ] Depois de **T-07**: confirmar o padrão "tudo ligado" para quem atualiza antes de qualquer release com as mensagens.
- [ ] Antes de **T-19**: confirmar que o app roda na máquina de referência (assinatura) ou combinar a outra máquina.
- [ ] Depois de **T-19**: revisar com o mantenedor as constantes ajustadas (validade, limiares) e as lacunas 1 e 3 da SPEC-UI-002.
- [ ] Antes da tag que anuncia a funcionalidade: notas da versão em `docs/notas-de-versao/` e roteiro manual aprovado.

## 9. Questões em aberto

- [ ] Validade de 5 s, limiar de 0,2 s e alerta de 3 voltas: confirmar depois do primeiro teste no jogo. — *responsável: Alexsir-Wolf* — *bloqueia: T-19*
- [ ] As frases de corrida vão no `catalog/spotter.json` ou num catálogo próprio? Decidir no início da T-04 pelo que o PackTool já suporta. — *responsável: Alexsir-Wolf* — *bloqueia: T-04*
