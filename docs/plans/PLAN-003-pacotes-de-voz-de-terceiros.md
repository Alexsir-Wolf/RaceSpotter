# Plano de Execução: Pacotes de voz de terceiros

**PRD de referência:** [docs/prds/PRD-003-pacotes-de-voz-de-terceiros.md](../prds/PRD-003-pacotes-de-voz-de-terceiros.md)
**SPEC-UI de referência:** [docs/prototype/SPEC-UI-003-pacotes-de-voz-de-terceiros.md](../prototype/SPEC-UI-003-pacotes-de-voz-de-terceiros.md)
**Cliente/Produto:** RaceSpotter (open source, MIT)
**Stack:**
- .NET 10 NativeAOT (C#), Avalonia 12 (interface em código), Concentus (Opus), NLayer (MP3, novo)
- testes com xUnit v3 na Microsoft.Testing.Platform

**Autor:** Alexsir-Wolf
**Data:** 2026-12-08
**Status:** Rascunho

> As tarefas deste plano são citadas como `T-XX do PLAN-003` fora dele. As branches seguem `task/PLAN-003-T-XX`, e o `check_commit` roda com `--plan docs/plans/PLAN-003-pacotes-de-voz-de-terceiros.md`.

---

## 1. Resumo executivo

O plano entrega os pacotes de voz de terceiros do PRD-003, seguindo a ADR-010:
- **Fundação (horizontal):** carregamento defensivo dos pacotes, a montagem movida do PackTool para o Audio e o roteiro no Localization.
- **Montagem:** MP3, arquivos ignorados, execução em segundo plano com cancelamento e gravação atômica, e as regras de id.
- **Gestão:** instalar, remover, recarregar, cobertura e "Ouvir" com reserva, tudo no Runtime e testável sem interface.
- **Interface:** as alterações de Voz e idioma (UI-05) e a tela Criar pacote (UI-08).
- **Fechamento:** validação no app instalado e medição do spotter com uma montagem rodando.

## 2. Estratégia de entrega

**Modelo de entrega:** incremental. As tarefas de fundação e de montagem não mudam nada visível no app: o PackTool continua gerando os mesmos pacotes. A interface (T-10 e T-11) só entra quando a gestão do Runtime estiver pronta. A release que anuncia a funcionalidade só sai depois da T-12.

**Critério geral de "pronto":** todos os `CA-59` a `CA-72` verdes; o `CA-63` também pela medição no app instalado.

**Prontidão específica:**
- Os pacotes oficiais Faber e Joe, remontados pelo `PackBuilder`, têm o mesmo volume integrado (±0,5 LU) e a mesma lista de clipes que os atuais.
- O publish NativeAOT continua sem aviso de trimming, com o NLayer.
- O caminho crítico continua com 0 B por frame (nada da montagem roda nele).

## 3. Premissas e decisões

> ⚠️ **Premissa:** a validação no app instalado (T-12) depende de o app rodar na máquina de referência, o que exige a assinatura de código (T-28 do PLAN-001), ou de outra máquina. Até lá, tudo é validado pelos testes na CI.
> ⚠️ **Premissa:** o roteiro cobre as chaves que o catálogo tiver quando a T-03 for executada. Se o PLAN-002 (chaves `race.*` e `num.*`) ainda não tiver sido integrado, o `CA-59` é verificado com as chaves do spotter e completado depois, sem nova tarefa.
> ⚠️ **Premissa:** os limites de 15 s por clipe, 10 MB por arquivo e 200 MB por pacote (RN-63, RN-69) ficam como constantes nomeadas, fáceis de ajustar.

- **Decisão:** montagem no Audio, compartilhada com o PackTool; MP3 com NLayer; manifesto no formato 1 com campos opcionais; oficial ou de terceiro pela pasta — *referência: ADR-010*
- **Decisão:** voz pré-gerada em `.rspack`, decodificada ao carregar — *referência: ADR-005*
- **Decisão:** nada da montagem no caminho crítico — *referência: ADR-002*
- **Decisão:** interface Avalonia em código, lógica de tela no Runtime — *referência: ADR-006*

## 4. Mapa de dependências

```mermaid
graph TD
    T01[T-01 Carregamento defensivo] --> T08[T-08 Instalar, remover e recarregar]
    T02[T-02 PackBuilder no Audio] --> T04[T-04 MP3 com NLayer]
    T02 --> T05[T-05 Arquivos ignorados]
    T02 --> T06[T-06 Montagem em segundo plano]
    T06 --> T07[T-07 Ids e substituição]
    T07 --> T08
    T08 --> T09[T-09 Cobertura e Ouvir]
    T03[T-03 Roteiro no Localization] --> T10[T-10 Voz e idioma]
    T09 --> T10
    T04 --> T11[T-11 Criar pacote]
    T05 --> T11
    T10 --> T11
    T11 --> T12[T-12 Validação no app]
```

## 5. Fases

### Fase 1: Fundação

**Objetivo da fase:** o carregamento resiste a pacote hostil, a montagem vive no Audio e o roteiro vem do catálogo.

**Critério de conclusão da fase:** o PackTool gera os pacotes oficiais pelo `PackBuilder` e pelo roteiro do Localization, e um pacote hostil é recusado no carregamento.

---

#### T-01 — Carregamento defensivo de pacotes

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** nenhuma
- **Implementa:** RN-69
- **Valida:** CA-70
- **Decisões base:** ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
O `VoicePack.Load` passa a validar, antes de decodificar qualquer clipe:
- caminhos do manifesto sem raiz e sem `..`; no pacote em pasta, o caminho resolvido fica dentro da pasta;
- tamanho do `.rspack` até 200 MB e tamanho descompactado de cada entrada até 10 MB, conferido também durante a leitura (sem confiar só no cabeçalho do zip);
- clipe decodificado de até 15 s.
A recusa lança `InvalidDataException` com o motivo, que o `SpotterService` já registra no log sem derrubar os outros pacotes.

**Critério de aceite (testável):**
- Cada linha do esquema do `CA-70` é recusada com um motivo distinto, e um pacote válido na mesma pasta carrega.
- Os pacotes oficiais atuais continuam carregando.

**Testes a escrever:**
- *Unit:* pacotes sintéticos em memória para cada problema do `CA-70` (`VoicePackSecurityTests`); entrada que declara 1 KB e descompacta 11 MB.
- *Integration:* pasta com um pacote hostil e um válido, carregada pelo `SpotterService`.

**Riscos / pontos de atenção:**
- O limite de 15 s não pode recusar nenhuma frase dos pacotes oficiais; conferir a maior duração atual antes de fixar a constante.

---

#### T-02 — PackBuilder no Audio, usado pelo PackTool

- **Status:** Concluído
- **Complexidade:** Média
- **Depende de:** nenhuma
- **Implementa:** RN-59, RN-61
- **Valida:**
- **Decisões base:** ADR-005, ADR-010
- **Portas de mão única:** contrato do `pack.json` (campos opcionais `author`, `license` e `credit` no formato 1)

**Descrição:**
Refactor em duas etapas na mesma tarefa (expandir e migrar):
- leitura de WAV, reamostragem, corte de silêncio e LUFS saem do PackTool para `RaceSpotter.Audio.Packs.Building`, sem mudar o algoritmo;
- `PackBuilder` monta o pacote a partir da pasta, um arquivo por vez, gravando direto na entrada do zip; recebe as opções do pacote e o conjunto de chaves válidas;
- `VoicePackManifest` ganha `Author`, `License` e `Credit` opcionais;
- o `packtool build` passa a chamar o `PackBuilder`, com `--autor`, `--licenca` e `--credito`.

**Critério de aceite (testável):**
- O pacote Faber remontado pelo `PackBuilder` tem os mesmos arquivos e chaves que o atual, e cada clipe fica a ±0,5 LU do original.
- Um manifesto com os campos novos é lido; um manifesto sem eles continua válido.
- O PackTool não tem mais código próprio de processamento de áudio.

**Testes a escrever:**
- *Unit:* reamostragem, corte de silêncio e LUFS com sinais sintéticos (seno de 1 kHz a −20 dBFS mede o valor esperado), agora no projeto de testes do Audio.
- *Unit:* manifesto com e sem os campos opcionais, ida e volta pelo JSON.
- *Integration:* montar um pacote a partir de WAVs sintéticos e carregar com `VoicePack.Load`.

**Riscos / pontos de atenção:**
- O processamento não tinha testes no PackTool. Escrever os testes de caracterização antes de mover o código.

**Nota de execução:** os WAVs de origem do Faber não estão no repositório. Sobre os clipes decodificados do pacote atual, o PackTool antigo e o novo geram entradas idênticas byte a byte (conferido à mão). O teste da CI remonta a partir desses clipes: aplica ±0,5 LU aos clipes sem limitador e, nos que passam de −1 dBFS depois do Opus, aceita até 1,5 LU mais baixo, porque o limitador corta de novo a cada geração (R-01 e R-03 da REVIEW-T-02-PLAN-003-2026-12-08).

---

#### T-03 — Roteiro de gravação no Localization

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** nenhuma
- **Implementa:** RN-57
- **Valida:** CA-59
- **Decisões base:** ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
A geração do CSV (`arquivo;chave;frase`, UTF-8 com BOM) sai do `packtool script` para o `PhraseCatalog`, cobrindo todos os catálogos carregados (spotter e, quando existirem, corrida e números). O nome do arquivo no roteiro passa a ser `<chave>_<n>` com a extensão `.wav`, e o texto da dica diz que `.mp3` também vale. O `packtool script` chama a função nova.

**Critério de aceite (testável):**
- O CSV em pt-BR tem uma linha por variação de cada chave do catálogo, e o campo frase com `;` ou aspas sai escapado.
- O `packtool script` gera o mesmo conteúdo que a função do Localization.

**Testes a escrever:**
- *Unit:* `CA_59_roteiro_cobre_o_catalogo_inteiro` (contagem de linhas igual à soma das variações; prefixos presentes).
- *Unit:* escape de `;` e de aspas.

---

### Fase 2: Montagem

**Objetivo da fase:** a montagem aceita o que o usuário entrega, roda em segundo plano e respeita os ids.

**Critério de conclusão da fase:** o Runtime monta um pacote de WAV e MP3 numa thread de prioridade baixa, cancelável, sem deixar arquivo parcial, e recusa o id de um oficial.

---

#### T-04 — MP3 com NLayer

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-02
- **Implementa:** RN-60
- **Valida:** CA-60
- **Decisões base:** ADR-010
- **Portas de mão única:** dependência nova (NLayer, MIT) no `Directory.Packages.props` e no `THIRD-PARTY-NOTICES.md`

**Descrição:**
O `PackBuilder` aceita `<chave>_<n>.mp3`, decodificado pelo NLayer para float e convertido para mono antes do processamento comum. Medir o tamanho do publish NativeAOT antes e depois e registrar no PR.

**Critério de aceite (testável):**
- Pasta com um WAV e um MP3 gera um pacote com os dois clipes em 48 kHz, mono, Opus, a −16 LUFS ±1.
- O publish NativeAOT do App passa sem aviso.

**Testes a escrever:**
- *Integration:* `CA_60_pacote_com_wav_e_mp3` com um MP3 pequeno de teste (gerado e licenciado pelo próprio projeto, CC0) em `tests/`.
- *Unit:* MP3 estéreo vira mono.

**Riscos / pontos de atenção:**
- O MP3 de teste entra no repositório: precisa ser gerado pelo projeto (tom sintético), nunca de terceiros.

---

#### T-05 — Arquivos ignorados e pasta sem áudio

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** T-02
- **Implementa:** RN-60, RN-63, RN-64
- **Valida:** CA-61, CA-62
- **Decisões base:** ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
O `PackBuilder` devolve um relatório: chaves montadas, cobertura e arquivos ignorados com o motivo (ilegível, chave desconhecida, mais de 15 s depois do corte). Pasta sem nenhum arquivo no formato do roteiro falha antes de começar; leitura completa sem nenhum clipe válido falha sem gerar pacote.

**Critério de aceite (testável):**
- Os quatro arquivos do `CA-62` produzem um pacote com um clipe e três motivos distintos no relatório.
- A pasta do `CA-61` falha com o erro do formato esperado, sem criar arquivo.

**Testes a escrever:**
- *Unit:* `CA_61_pasta_sem_audio_no_formato_do_roteiro`, `CA_62_arquivos_invalidos_sao_ignorados_e_listados`.

---

#### T-06 — Montagem em segundo plano, cancelável e atômica

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-02
- **Implementa:** RN-62
- **Valida:** CA-64
- **Decisões base:** ADR-002, ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
O `VoicePackManager` (Runtime) roda o `PackBuilder` numa `Thread` dedicada em `BelowNormal`, uma montagem por vez, com progresso publicado para a UI e `CancellationToken`. Grava em `<id>.rspack.partial` e renomeia no fim; apaga o `.partial` no cancelamento, na falha e ao iniciar o app.

**Critério de aceite (testável):**
- Cancelar no meio não deixa `.rspack` novo nem `.partial` na pasta.
- A thread da montagem tem prioridade `BelowNormal` e não é a de telemetria nem a de áudio.
- Uma segunda montagem enquanto outra roda é recusada.

**Testes a escrever:**
- *Unit:* `CA_64_cancelamento_nao_deixa_pacote_parcial`, com um `PackBuilder` que espera um sinal entre arquivos.
- *Unit:* prioridade da thread; limpeza do `.partial` órfão ao iniciar.

**Riscos / pontos de atenção:**
- O `CA-63` (p99 do spotter com montagem) só é medido na T-12; aqui só a prioridade e o isolamento de thread.

---

#### T-07 — Ids, nomes reservados e substituição

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** T-06
- **Implementa:** RN-58, RN-66
- **Valida:** CA-67, CA-68
- **Decisões base:** ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
- O id do pacote montado é `user-` mais o nome em minúsculas, sem acento, com hífen no lugar de espaço.
- Pacotes da pasta do executável são oficiais; os ids deles ficam reservados.
- Montar com o id de um pacote de terceiro existente exige confirmação explícita (parâmetro), senão é recusado com o motivo "existe".
- No carregamento, dois pacotes de terceiros com o mesmo id: só o primeiro em ordem alfabética do arquivo entra, e o conflito vai para o log.

**Critério de aceite (testável):**
- "Minha Voz Ação" vira `user-minha-voz-acao`.
- Montar ou instalar com o id de um oficial é recusado; o oficial continua carregado.
- Sem confirmação, o pacote de terceiro existente não muda.

**Testes a escrever:**
- *Unit:* derivação do id (acentos, espaços repetidos, símbolos); `CA_67_id_de_pacote_oficial_e_reservado`; `CA_68_substituir_pacote_de_terceiro_pede_confirmacao`; conflito de id na pasta.

---

### Fase 3: Gestão

**Objetivo da fase:** toda a lógica da tela Voz e idioma existe no Runtime, testável sem interface.

**Critério de conclusão da fase:** o estado da página (lista, marcas, cobertura, créditos, ações e resultados) sai de um objeto do Runtime coberto por testes.

---

#### T-08 — Instalar, remover, recarregar e abrir pasta

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-01, T-07
- **Implementa:** RN-65, RN-67
- **Valida:** CA-66, CA-69
- **Decisões base:** ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
- **Instalar:** valida o `.rspack` com o `VoicePack.Load` (inclui a T-01) e as regras de id da T-07 antes de copiar para a pasta do usuário.
- **Remover:** só pacotes de terceiros; apaga o arquivo e, se era o escolhido, troca o `VoicePackId` para o oficial do idioma.
- **Recarregar:** dispara o carregamento em segundo plano que já existe, mantendo o escolhido; a troca da tabela de frases acontece como na mudança de taxa da saída.
- **Abrir pasta:** cria a pasta do usuário se não existir e devolve o caminho para o App abrir no Explorer.

**Critério de aceite (testável):**
- `.rspack` sem `pack.json` não é copiado e o resultado traz "pack.json ausente".
- Remover o escolhido deixa o oficial do mesmo idioma escolhido, e remover um oficial é recusado.
- A recarga com o spotter falando não lança exceção nem toca clipe de pacote removido.

**Testes a escrever:**
- *Unit:* `CA_66_pacote_pronto_invalido_nao_e_instalado`, `CA_69_remover_o_pacote_escolhido_volta_para_o_oficial`.
- *Integration:* recarga durante uma fala, com o mixer de teste.

---

#### T-09 — Cobertura, créditos e "Ouvir" com reserva

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-08
- **Implementa:** RN-59, RN-64, RN-68
- **Valida:** CA-65, CA-71, CA-72
- **Decisões base:** ADR-005, ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
O estado da página Voz e idioma no Runtime (`VoicePageState` ou extensão do existente) passa a trazer, por pacote: marca de oficial ou de terceiro, cobertura (variações presentes sobre o total do catálogo e se o spotter está completo) e os créditos declarados. "Ouvir" toca uma chave num pacote escolhido pela fila normal e informa se a frase veio de outro pacote, e de qual.

**Critério de aceite (testável):**
- As três linhas do esquema do `CA-65` produzem os textos esperados.
- Ouvir uma chave ausente toca a do oficial do idioma e devolve o nome dele.
- Pacote sem créditos não gera linha vazia.

**Testes a escrever:**
- *Unit:* `CA_65_cobertura_do_pacote_parcial` (com os três exemplos), `CA_71_ouvir_frase_ausente_toca_a_reserva`, `CA_72_creditos_aparecem_quando_declarados`.

---

### Fase 4: Interface

**Objetivo da fase:** o usuário faz tudo pela janela.

**Critério de conclusão da fase:** todos os estados da UI-05 e da UI-08 da SPEC-UI-003 implementados, com textos em pt-BR e en.

---

#### T-10 — Voz e idioma: gestão, roteiro e "Ouvir"

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-03, T-09
- **Implementa:** RN-57, RN-58, RN-59, RN-64, RN-65, RN-66, RN-67, RN-68
- **Valida:** CA-59, CA-65, CA-66, CA-69, CA-71, CA-72
- **Decisões base:** ADR-006, ADR-010
- **Portas de mão única:** nenhuma
- **Telas:** UI-05 (confirmarRemocao, pacoteInstalado, instalacaoRecusada, confirmarSubstituicao, fraseReserva, recarregando)

**Descrição:**
A página Voz e idioma ganha os cartões "Gerenciar pacotes" e "Criar um pacote", a marca, a cobertura, os créditos e o "Remover" em cada pacote, e os seletores de pacote e frase em "Ouvir uma frase". Componentes novos no `UiKit`: `ChoiceRow` e `InlineConfirm`. Seletores de arquivo pelo `StorageProvider`. Os textos entram no `UiText` em pt-BR e en.

**Critério de aceite (testável):**
- Cada estado da UI-05 listado em `Telas:` aparece nas condições da SPEC-UI-003.
- A paridade de chaves do `UiText` continua verde.
- O publish NativeAOT passa sem aviso.

**Testes a escrever:**
- *Unit (Runtime):* as decisões de tela que ainda não estiverem cobertas pela T-09 (por exemplo, qual confirmação mostrar para cada resultado da instalação).
- *Manual:* item novo no `docs/testes/manual.md` para instalar, remover e ouvir.

---

#### T-11 — Tela Criar pacote

- **Status:** Pendente
- **Complexidade:** Média
- **Depende de:** T-04, T-05, T-10
- **Implementa:** RN-58, RN-59, RN-60, RN-61, RN-62, RN-63, RN-64, RN-66
- **Valida:** CA-60, CA-61, CA-62, CA-64, CA-67, CA-68
- **Decisões base:** ADR-006, ADR-010
- **Portas de mão única:** nenhuma
- **Telas:** UI-08 (default, nomeReservado, semArquivos, confirmarSubstituicao, montando, concluido, cancelado, falha)

**Descrição:**
A UI-08 abre na área de conteúdo a partir da UI-05, com "Voltar". Formulário com pasta, nome, idioma, tipo, rádio e créditos; progresso, cancelamento e relatório vindos do `VoicePackManager`. Sair da tela ou fechar a janela não cancela; ao voltar, a tela mostra o estado atual. Componentes novos no `UiKit`: `TextRow` e `ProgressRow`.

**Critério de aceite (testável):**
- Cada estado da UI-08 aparece nas condições da SPEC-UI-003.
- "Usar este pacote" escolhe o pacote criado e volta para a UI-05.
- A validação do formulário (pasta e nome obrigatórios, nome reservado) vem de um estado do Runtime testado.

**Testes a escrever:**
- *Unit (Runtime):* estado do formulário (`CreatePackFormState`): botão habilitado, nome reservado, transições de montando para concluído, cancelado e falha.
- *Manual:* item novo no `docs/testes/manual.md` para criar um pacote com WAV e MP3 e cancelar outro.

---

### Fase 5: Validação

**Objetivo da fase:** confirmar no app instalado o que os testes não alcançam.

**Critério de conclusão da fase:** roteiro manual aprovado e medição do spotter com montagem registrada.

---

#### T-12 — Validação no app instalado e medição com montagem

- **Status:** Pendente
- **Complexidade:** Baixa
- **Depende de:** T-11
- **Implementa:** RN-62
- **Valida:** CA-63
- **Decisões base:** ADR-002, ADR-010
- **Portas de mão única:** nenhuma

**Descrição:**
No app instalado: exportar o roteiro, montar um pacote com áudios reais (gravação própria e MP3 de um TTS), usar no LMU e medir o p99 do `audioprobe` com uma montagem de 200 arquivos rodando. Atualizar o `README`, o `docs/voice-packs/gravacao.md` (fluxo pelo app) e as notas da versão.

**Critério de aceite (testável):**
- p99 do evento à fala dentro do RN-30 com a montagem rodando, registrado em `docs/testes/desempenho.md`.
- Roteiro manual da T-10 e da T-11 aprovado.

**Testes a escrever:**
- *Manual:* medição com `tools\measure-process.ps1` e `audioprobe` durante a montagem.

**Riscos / pontos de atenção:**
- Depende de o app rodar na máquina de referência (assinatura, T-28 do PLAN-001).

---

## 6. Testes transversais

- [ ] **Regressão do spotter:** a suíte e os replays do PRD-001 continuam verdes em todas as tarefas.
- [ ] **Paridade de textos:** `UiText` com pt-BR e en para tudo que for novo.
- [ ] **Pacotes oficiais:** carregam sem nenhuma recusa da T-01 e continuam idênticos depois da T-02.

## 7. Rollback e contingência

- **`pack.json` (T-02):** os campos novos são opcionais. Uma versão anterior do app ignora os campos e carrega o pacote.
- **NLayer (T-04):** se o publish AOT falhar ou o tamanho crescer demais, o MP3 sai do escopo e a montagem aceita só WAV, com o roteiro avisando.
- **Pacotes de terceiros:** apagar a pasta `%APPDATA%\RaceSpotter\packs` volta o app aos oficiais.

## 8. Pontos de validação humana

- [ ] Depois de **T-02**: ouvir o pacote Faber remontado ao lado do atual antes de integrar.
- [ ] Depois de **T-10**: conferir a página Voz e idioma e decidir a lacuna 3 da SPEC-UI-003 (UI-08 como tela própria).
- [ ] Antes de **T-12**: confirmar que o app roda na máquina de referência (assinatura) ou combinar a outra máquina.
- [ ] Antes da tag que anuncia a funcionalidade: notas da versão em `docs/notas-de-versao/` e roteiro manual aprovado.

## 9. Questões em aberto

- [ ] Mostrar na lista os pacotes recusados no carregamento, com o motivo (lacuna 1 da SPEC-UI-003)? — *responsável: Alexsir-Wolf* — *bloqueia: T-10*
