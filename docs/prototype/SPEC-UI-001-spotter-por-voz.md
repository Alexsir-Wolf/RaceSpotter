# SPEC-UI-001: Spotter por voz

> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **Modo:** Ingestão (app já implementado)
> **Artefato visual:**
> - interface implementada em `src/RaceSpotter.App/`;
> - capturas em `docs/images/` (`painel.png`, `spotter.png`, `voz.png`, `audio.png`);
> - design aprovado em [RaceSpotter — Interface](https://claude.ai/artifact/VPoA1GaWRj1ir8HSBHE69i).
> **Fidelidade:** Alta fidelidade (app em produção na 0.1.0)
> **Autor:** Alexsir-Wolf
> **Data:** 2026-12-01
> **Status:** Em revisão

> As mensagens de corrida (PRD-002) acrescentam a página Corrida (UI-07) e estados novos no Painel e em Voz e idioma: ver `SPEC-UI-002-mensagens-de-corrida.md`.
>
> Os pacotes de voz de terceiros (PRD-003) acrescentam a tela Criar pacote (UI-08) e estados novos em Voz e idioma: ver `SPEC-UI-003-pacotes-de-voz-de-terceiros.md`.

---

## 1. Contexto de interface

**Arquétipo:** app de operação em segundo plano (tray), com uma janela de configurações e um painel ao vivo.

**Dispositivo alvo:** Desktop Windows. Janela de 1180 × 780, com mínimo de 900 × 560.

**Stack de frontend:** Avalonia 12 com a interface montada em C#, sem XAML e sem bindings por reflexão, e tray nativo (`TrayIcon` e `NativeMenu`) (ADR-006).

**Origem das informações deste documento:**

| Fonte | O que veio dela |
|---|---|
| Código (`src/RaceSpotter.App`) | Telas, elementos, estados implementados, navegação e textos (`UiText`) |
| Capturas (`docs/images`) | Layout das páginas Painel, Spotter, Voz e Áudio |
| PRD-001 | Todos os estados derivados do PRD implementados |
| Arquitetura | Stack, tray primeiro, janela descartada ao fechar |

---

## 2. Tokens de design

Ver `src/RaceSpotter.App/Ui/Palette.cs`. Os valores não são duplicados aqui. Em resumo:
- **Tema:** escuro de cockpit, sem tema claro.
- **Âmbar:** indica rádio e spotter.
- **Cores de lado no radar:** laranja para a esquerda e azul para a direita.
- **Status:** verde para conectado.
- **Fontes:** Inter nos títulos, monoespaçada nos números.

O ícone do tray acompanha o tema da barra de tarefas (claro ou escuro).

---

## 3. Inventário de telas

| ID | Tela | Acesso | Persona | Implementa (RN) | Valida (CA) |
|---|---|---|---|---|---|
| UI-01 | Menu do tray | Ícone na bandeja | Piloto | RN-16, RN-22, RN-23, RN-24, RN-28 | CA-17, CA-21, CA-23, CA-27 |
| UI-02 | Painel | Janela → Painel (clique no tray) | Piloto | RN-02, RN-15, RN-21, RN-22, RN-23, RN-24, RN-31 | CA-19, CA-20, CA-21 |
| UI-03 | Jogos | Janela → Jogos | Piloto | RN-20 | CA-22 |
| UI-04 | Spotter | Janela → Spotter | Piloto | RN-03, RN-04, RN-05, RN-07, RN-08, RN-10, RN-11, RN-25, RN-26 | CA-13, CA-24, CA-29 |
| UI-05 | Voz e idioma | Janela → Voz e idioma | Piloto | RN-13, RN-15, RN-27 | CA-15, CA-26 |
| UI-06 | Áudio e rádio | Janela → Áudio e rádio | Piloto | RN-16, RN-17, RN-29 | CA-28, CA-30 |

---

## 4. Telas em detalhe

### UI-01 — Menu do tray

**Propósito:** controlar o spotter sem abrir a janela.

**Acesso:** clique direito no ícone da bandeja. O clique esquerdo abre a janela no Painel (UI-02).

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-22 | A primeira linha, desabilitada, mostra o status. O tooltip repete "RaceSpotter · status" |
| RN-24 | Itens: "Spotter ativo" (com marcação), "Testar voz", "Silenciar por 10 minutos" ou "Voltar a falar", "Abrir configurações" e "Sair do RaceSpotter" |
| RN-28 | Com uma versão baixada, aparece o item "Atualização X pronta: reiniciar agora" no topo |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Aguardando | `UI-01.aguardando` | Nenhum jogo conectado | "Aguardando um jogo" | Código |
| Conectando | `UI-01.conectando` | Jogo detectado, sem conexão ainda | "Le Mans Ultimate aberto, conectando…" (mesmo texto do Painel) | **Não implementado:** texto removido; o serviço só conhece o jogo depois de conectar (ver lacuna 7) |
| Layout incompatível | `UI-01.layoutIncompativel` | Layout do jogo não bate (RN-23) | "Le Mans Ultimate: versão do jogo incompatível…" | Código (T-13) |
| Conectado | `UI-01.conectado` | Jogo conectado | "Conectado ao Le Mans Ultimate" | Código |
| Silenciado | `UI-01.silenciado` | Silêncio de 10 min ativo | "Silenciado até 14:32" e o item "Voltar a falar" | Código |
| Desligado | `UI-01.desligado` | Spotter desligado | "Spotter ativo" sem marcação | Código |
| Atualização pronta | `UI-01.atualizacao` | O Velopack baixou uma versão nova | O item de atualização no topo, seguido de um separador | Código |
| Aguardando sessão | `UI-01.aguardandoSessao` | Jogo no menu, sem sessão | "Jogo aberto, aguardando sessão" | Código (T-14) |

**Navegação:**
- "Abrir configurações" ou clique esquerdo → `UI-02`. Se a janela já estiver aberta, ela é trazida para a frente.
- "Sair do RaceSpotter" → encerra o app.

**Observações:** os textos mudam na hora quando o idioma é trocado (RN-27).

---

### UI-02 — Painel

**Propósito:** ver o status, o radar lateral ao vivo e os últimos avisos.

**Acesso:** janela de configurações, primeira página da navegação lateral.

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-02 | O radar acende a zona ESQ ou DIR enquanto há um aviso daquele lado. O último aviso aparece em destaque âmbar |
| RN-22 | O status no cabeçalho tem um ponto colorido e o texto: aguardando, conectado com a frequência em Hz, silenciado ou layout incompatível |
| RN-24 | O interruptor "Spotter ativo" fica no cabeçalho, e o botão "Testar voz" no cartão de voz |
| RN-31 | O cartão "Desempenho" mostra a leitura em Hz |
| RN-15 | O cartão "Voz ativa" mostra o nome do pacote, ou "Nenhum pacote de voz instalado" |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Aguardando | `UI-02.aguardando` | Sem jogo | Ponto cinza e "Aguardando um jogo" | Código |
| Conectando | `UI-02.conectando` | Jogo detectado, sem conexão ainda | "Le Mans Ultimate aberto, conectando…" | **Não implementado:** inalcançável (ver lacuna 7) |
| Conectado | `UI-02.conectado` | Jogo conectado | Ponto verde e "Conectado ao Le Mans Ultimate · 51 Hz" | Código e captura |
| Radar ativo | `UI-02.radar` | Aviso de lado em curso | A zona do lado acende em laranja ou azul | Código e captura |
| Silenciado | `UI-02.silenciado` | Silêncio ativo | "Silenciado até 14:32" | Código |
| Sem pacote | `UI-02.semPacote` | Nenhum `.rspack` carregado | "Nenhum pacote de voz instalado" | Código |
| Erro de áudio | `UI-02.erroAudio` | A saída WASAPI falhou | Faixa vermelha "Sem saída de áudio: {erro}" | Código |
| Sem histórico | `UI-02.semHistorico` | Nenhum aviso ainda | "Nenhum aviso ainda." | Código |
| Aguardando sessão | `UI-02.aguardandoSessao` | Jogo no menu, memória zerada | Linha de status "Jogo aberto, aguardando sessão", sem "0 Hz", e ponto cinza. O cartão "Desempenho" continua mostrando a frequência, como em "Aguardando um jogo" | Código (T-14) |
| Layout incompatível | `UI-02.layoutIncompativel` | Tamanho ou dados do layout não batem | Ponto e texto vermelhos: "Le Mans Ultimate: versão do jogo incompatível. Verifique se há atualização do RaceSpotter." O tray mostra o mesmo texto | Código (T-13) |
| Histórico com corrida | `UI-02.historicoCorrida` | Mensagem de corrida falada (PRD-002) | Ver SPEC-UI-002 | Derivado do PRD-002 (RN-56) |

**Elementos principais:**
- Cabeçalho com título, status e o interruptor "Spotter ativo".
- Cartão "Radar lateral" com as zonas ESQ, VOCÊ e DIR e o último aviso.
- Cartões "Voz ativa" (com "Testar voz") e "Desempenho".
- Cartão "Últimos avisos", com até 6 itens no formato `HH:mm:ss` mais o texto do aviso.

**Navegação:** navegação lateral para UI-03 a UI-06.

**Observações:** a página atualiza a 4 Hz só enquanto a janela está aberta (ADR-002). A lista de avisos só é remontada quando chega um aviso novo.

---

### UI-03 — Jogos

**Propósito:** escolher em quais jogos o spotter atua e se o app inicia com o Windows.

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-20 | Cada jogo tem um cartão com o interruptor "Ativar spotter neste jogo". Um jogo desligado não conecta |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-03.default` | Sempre | 4 cartões em grade 2 × 2 e o cartão "Inicialização" | Código |
| Disponível | `UI-03.disponivel` | Jogo com adaptador (LMU) | Selo verde "Disponível" | Código |
| Em breve | `UI-03.emBreve` | Jogo sem adaptador (AMS2, ACC, iRacing) | Selo cinza "Em breve" | Código |

**Elementos principais:**
- Cartões de jogo, cada um com um selo e um interruptor.
- Cartão "Inicialização" com "Iniciar com o Windows" (abre minimizado no tray).

**Observações:** "Iniciar com o Windows" não tem regra no PRD (ver a lacuna 4).

---

### UI-04 — Spotter

**Propósito:** ajustar os tempos e o comportamento dos avisos.

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-04 | Controle deslizante "Repetir 'ainda aí' a cada", de 1 a 8 s, em passos de 0,5 |
| RN-05 | "Espera antes do 'livre'" (0 a 1000 ms) e "Espera do 'livre' em oval" (0 a 1500 ms) |
| RN-03 | "Confirmar sobreposição por", de 0 a 300 ms |
| RN-07 | "Velocidade mínima", de 0 a 100 km/h |
| RN-02 | Interruptor "Avisar três lado a lado" |
| RN-11 | Interruptores "Modo oval" e "Em oval, por dentro é a esquerda" |
| RN-08 | Interruptor "Ignorar carros no pit lane" |
| RN-10 | "Dimensões do carro": comprimento de 3,5 a 6 m e largura de 1,5 a 2,3 m |
| RN-25 | As mudanças valem na hora. "Restaurar padrão" volta aos valores de fábrica |
| RN-26 | Cartão "Perfil do jogo" no topo: seletor com LMU, AMS2, ACC e iRacing. A página edita o perfil do jogo escolhido; o do jogo conectado é aplicado sozinho |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-04.default` | Sempre | Cartões Tempos, Comportamento e Dimensões, em duas colunas | Código e captura |
| Restaurado | `UI-04.restaurado` | Depois de "Restaurar padrão" | O perfil do jogo escolhido volta aos valores de fábrica, e a página é remontada | Código |
| Perfil por jogo | `UI-04.perfil` | Sempre | Seletor "Perfil do jogo", aberto no jogo conectado (ou no LMU, sem jogo); jogos sem adaptador aparecem como "(em breve)". Abaixo, "Este é o jogo conectado: as mudanças valem na hora.", a dica de que cada jogo tem o próprio perfil ou, para jogo sem adaptador, que o perfil vale quando ele chegar. A dica acompanha a conexão com a página aberta | Código (T-25, T-30) |

**Observações:** o rótulo diz "ainda aí", mas a frase falada é "Segura!" (ver a lacuna 5).

---

### UI-05 — Voz e idioma

**Propósito:** escolher o idioma da interface e o pacote de voz, e ouvir frases.

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-27 | O seletor "Idioma da interface" (Português (Brasil) ou English) remonta a janela na hora |
| RN-15 | A lista "Pacotes instalados" mostra o nome e o detalhe "idioma · Gravação humana ou TTS neural · rádio já gravado ou rádio em tempo real". O pacote escolhido fica em âmbar |
| RN-13 | "Ouvir uma frase" tem botões para 5 chaves do spotter, que tocam uma variação |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-05.default` | Há pacotes | Lista de pacotes, com o escolhido em destaque | Código e captura |
| Sem pacotes | `UI-05.semPacotes` | Nenhum `.rspack` encontrado | "Nenhum pacote encontrado. Coloque arquivos .rspack em: {pastas}" | Código |
| Pacote inválido | `UI-05.pacoteInvalido` | Pacote rejeitado na validação | Indicação do pacote rejeitado e do que falta | **Derivado do PRD (CA-15), não implementado na tela** |
| Voz reserva na corrida | `UI-05.vozReservaCorrida` | Pacote sem as frases de corrida (PRD-002) | Ver SPEC-UI-002 | Derivado do PRD-002 (RN-44) |
| Confirmar remoção | `UI-05.confirmarRemocao` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (RN-67) |
| Pacote instalado | `UI-05.pacoteInstalado` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (RN-65) |
| Instalação recusada | `UI-05.instalacaoRecusada` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (RN-65, RN-66) |
| Confirmar substituição | `UI-05.confirmarSubstituicao` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (RN-66) |
| Frase da reserva | `UI-05.fraseReserva` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (RN-68) |
| Recarregando | `UI-05.recarregando` | Gestão de pacotes de terceiros (PRD-003) | Ver SPEC-UI-003 | Derivado do PRD-003 (ADR-010) |

---

### UI-06 — Áudio e rádio

**Propósito:** ajustar o volume e o efeito de rádio.

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-29 | "Saída" mostra o seletor "Dispositivo de saída" (ou o texto fixo "Dispositivo padrão do Windows" com um dispositivo só) e o controle de volume |
| RN-17 | "Efeito de rádio": interruptor, intensidade, compressão, ruído de fundo, bipe ao abrir e bipe ao fechar |
| RN-16 | Dica: "O spotter sempre interrompe qualquer outra fala." |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-06.default` | Sempre | Cartões Saída e Efeito de rádio, em duas colunas | Código e captura |
| Escolha de dispositivo | `UI-06.dispositivo` | Mais de um dispositivo de saída, ou um escolhido salvo | Seletor com os dispositivos, sendo o padrão do Windows a primeira opção. Um escolhido que não está conectado aparece como "Dispositivo escolhido (desconectado)" | Código (T-19) |
| Dispositivo removido | `UI-06.dispositivoRemovido` | O dispositivo escolhido sumiu ou não abriu | Texto vermelho: "O dispositivo escolhido não está disponível. O áudio sai no padrão do Windows até ele voltar." Aparece e some com a página aberta, quando o dispositivo some ou volta | Código (T-19, T-30) |

---

## 5. Componentes reutilizáveis

Definidos em `src/RaceSpotter.App/Ui/UiKit.cs`.

| Componente | Usado em | Descrição | Estados |
|---|---|---|---|
| `Page` | UI-02 a UI-06 | Título, subtítulo e conteúdo com rolagem | default |
| `Card` | UI-02 a UI-06 | Cartão com título opcional | default |
| `ToggleRow` | UI-03, UI-04, UI-06 | Rótulo, dica e interruptor | ligado, desligado |
| `SliderRow` | UI-04, UI-06 | Rótulo, controle deslizante e valor formatado (s, ms, km/h, m, %) | default |
| `PrimaryButton` / `SecondaryButton` | UI-02, UI-04, UI-05 | Botões âmbar e neutro | default, hover |
| Navegação lateral | Janela (UI-02 a UI-06) | Logo, 5 itens e item ativo em destaque | ativo, inativo |
| Status com ponto | UI-02 (e o texto no UI-01) | Ponto colorido e texto de status | aguardando, conectado, silenciado, layout incompatível |

---

## 6. Fluxo de navegação

```mermaid
flowchart LR
    Tray[UI-01<br/>Menu do tray] -->|abrir configurações / clique| UI02[UI-02<br/>Painel]
    UI02 <--> UI03[UI-03<br/>Jogos]
    UI02 <--> UI04[UI-04<br/>Spotter]
    UI02 <--> UI05[UI-05<br/>Voz e idioma]
    UI02 <--> UI06[UI-06<br/>Áudio e rádio]
    UI05 -->|troca idioma| UI05
    Tray -->|atualização pronta| Restart[Reinicia na versão nova]
    UI02 -->|fechar janela| Tray
```

Ao fechar a janela, a árvore visual é descartada e o app continua no tray (ADR-006).

---

## 7. Cobertura do PRD

### Regras de negócio

| RN | Manifesta em | Status |
|---|---|---|
| RN-01, RN-06, RN-09, RN-12 | — | ⚠️ Regra do motor, sem interface própria; o efeito aparece no radar (UI-02.radar) |
| RN-02 | UI-02.radar, UI-04 | ✅ Coberta |
| RN-03, RN-04, RN-05 | UI-04 | ✅ Coberta |
| RN-07, RN-08 | UI-04 | ✅ Coberta (velocidade mínima e pit) |
| RN-10 | UI-04 | ✅ Coberta |
| RN-11 | UI-04 | ✅ Coberta |
| RN-13, RN-15 | UI-02, UI-05 | ✅ Coberta. ❌ Falta o estado de pacote inválido (UI-05.pacoteInvalido) |
| RN-14, RN-18, RN-19 | — | ⚠️ Carga de pacotes e PackTool (linha de comando), sem tela |
| RN-16 | UI-01, UI-02, UI-06 | ✅ Coberta |
| RN-17 | UI-06 | ✅ Coberta |
| RN-20 | UI-03 | ✅ Coberta |
| RN-21 | UI-02.aguardando | ✅ Coberta |
| RN-22 | UI-01.aguardandoSessao, UI-02.aguardandoSessao | ✅ Coberta (T-14) |
| RN-23 | UI-01.layoutIncompativel, UI-02.layoutIncompativel | ✅ Coberta |
| RN-24 | UI-01, UI-02 | ✅ Coberta |
| RN-25 | UI-04, UI-06 | ✅ Coberta |
| RN-26 | UI-04.perfil | ✅ Coberta (T-25) |
| RN-27 | UI-05 | ✅ Coberta |
| RN-28 | UI-01.atualizacao | ✅ Coberta |
| RN-29 | UI-06, UI-06.dispositivo, UI-06.dispositivoRemovido | ✅ Coberta (T-19) |
| RN-30 a RN-36 | — | ⚠️ Desempenho e distribuição, sem tela (a frequência aparece em UI-02) |

### Cenários Gherkin

| CA | Acontece em | Status |
|---|---|---|
| CA-01 a CA-12, CA-25 | UI-02.radar (efeito visível) | ⚠️ Comportamento do motor; verificado por teste e pelo roteiro manual |
| CA-13 | UI-04 | ✅ Coberto |
| CA-14, CA-16, CA-18 | — | ⚠️ Sem tela (carga e PackTool) |
| CA-15 | UI-05.pacoteInvalido | ❌ Estado não implementado |
| CA-17 | UI-01 / UI-02 ("Testar voz") | ✅ Coberto |
| CA-19 | UI-02.aguardando → UI-02.conectado | ✅ Coberto |
| CA-20 | UI-01/UI-02 `.aguardandoSessao` | ✅ Coberto (T-14) |
| CA-21 | UI-01 e UI-02 `.layoutIncompativel` | ✅ Coberto (T-13) |
| CA-22 | UI-03 | ✅ Coberto |
| CA-23 | UI-01 | ✅ Coberto |
| CA-24 | UI-04 | ✅ Coberto |
| CA-26 | UI-05 | ✅ Coberto |
| CA-27 | UI-01.atualizacao | ✅ Coberto |
| CA-28 | UI-06 | ✅ Coberto |
| CA-29 | UI-04.perfil | ✅ Coberto (T-25) |
| CA-30 | UI-06.dispositivo | ✅ Coberto (T-19) |
| CA-31, CA-32 | — | ⚠️ Medição e instalação, sem tela |

---

## 8. Lacunas e pendências

| # | Lacuna | Impacto | Decisão necessária |
|---|---|---|---|
| 1 | Estados `.aguardandoSessao`, `.layoutIncompativel`, `.perfil`, `.dispositivo` e `.dispositivoRemovido` só derivados do PRD, sem design | A implementação pode divergir do design aprovado | Seguir o padrão visual atual (status com ponto, faixa de aviso como `.erroAudio`) ou desenhar antes |
| 2 | CA-15 (pacote inválido) sem estado na tela | O usuário não sabe por que um pacote não aparece | Criar `UI-05.pacoteInvalido` ou aceitar que só fica no log |
| 3 | ~~A escolha de perfil por jogo depende da questão em aberto do PLAN-001~~ | — | Respondida: automático, com seletor do perfil em edição (T-25) |
| 4 | "Iniciar com o Windows" (UI-03) não tem RN no PRD | Funcionalidade existente sem rastreio | Adicionar uma RN ao PRD-001 ou aceitar como conveniência |
| 5 | O rótulo diz "ainda aí", mas a frase falada é "Segura!" | Texto da UI desalinhado com a voz | Trocar o rótulo para "Repetir 'Segura!' a cada" |
| 6 | O histórico (UI-02) descreve só os avisos de esquerda e direita; os de oval aparecem como esquerda e direita | Pequena divergência no modo oval | Aceitar ou mostrar "por dentro" e "por fora" no modo oval |
| 7 | Estados `.conectando` (UI-01 e UI-02) inalcançáveis: a conexão é tentada abrindo a memória do jogo, sem consultar processos, então não há "jogo aberto e ainda não conectado" | O texto "conectando…" nunca aparece | Remover o estado ou detectá-lo sem voltar a enumerar processos no ocioso |

---

## 9. Restrições de interface

- Sem XAML e sem bindings por reflexão: a interface é montada em código, compatível com NativeAOT (ADR-006).
- Tema escuro único.
- Textos sempre via `UiText`, com paridade entre pt-BR e en garantida por teste (RN-27).
- A janela atualiza a 4 Hz só quando está aberta, e é descartada ao fechar (ADR-002 e ADR-006).
