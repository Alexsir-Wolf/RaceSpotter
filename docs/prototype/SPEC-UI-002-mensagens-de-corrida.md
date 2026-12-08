# SPEC-UI-002: Mensagens de corrida

> **PRD de referência:** `docs/prds/PRD-002-mensagens-de-corrida.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-006, ADR-009)
> **Modo:** Híbrido. As telas existentes vêm da SPEC-UI-001 (ingestão do app); a página nova e os estados novos são especificados aqui.
> **Artefato visual:** nenhum novo. As telas usam os componentes do `src/RaceSpotter.App/Ui/UiKit.cs` e o padrão visual já aprovado na SPEC-UI-001.
> **Fidelidade:** especificação estrutural sobre o UiKit existente (estrutura, campos, estados e textos), sem protótipo visual novo.
> **Autor:** Alexsir-Wolf
> **Data:** 2026-12-08
> **Status:** Rascunho

Os IDs das telas continuam a numeração da SPEC-UI-001 (UI-01 a UI-06), como os RN e CA continuam a do PRD-001.

---

## 1. Contexto de interface

**Arquétipo, dispositivo e stack:** os mesmos da SPEC-UI-001 (app de tray com janela de configurações, Avalonia 12 em código, ADR-006).

**Origem das informações deste documento:**

| Fonte | O que veio dela |
|---|---|
| SPEC-UI-001 e código (`src/RaceSpotter.App`) | Navegação, componentes, padrão das páginas, histórico do Painel e página Voz e idioma |
| PRD-002 | Categorias, regras por sessão, reserva de voz e histórico (RN-38, RN-41, RN-44, RN-56) |
| Usuário (2026-12-08) | Página própria "Corrida", histórico no Painel, aviso em Voz e idioma, sem item no tray, fidelidade estrutural |

---

## 2. Tokens de design

Sem tokens novos. Ver `src/RaceSpotter.App/Ui/Palette.cs` e a seção 2 da SPEC-UI-001. As mensagens de corrida no histórico usam uma cor de destaque da paleta existente, diferente do âmbar do spotter. A escolha da cor fica na implementação, dentro da paleta.

---

## 3. Inventário de telas

| ID | Nome | Acesso | Persona | RN | CA |
|----|------|--------|---------|----|----|
| UI-07 | Corrida | Janela → Corrida (nova) | Piloto | RN-38, RN-39, RN-41 | CA-33, CA-34, CA-45 |
| UI-02 | Painel (alterada) | Janela → Painel | Piloto | RN-56 | CA-58 |
| UI-05 | Voz e idioma (alterada) | Janela → Voz e idioma | Piloto | RN-44 | CA-38 |

Telas sem mudança: UI-01 (tray), UI-03 (Jogos), UI-04 (Spotter) e UI-06 (Áudio e rádio). As mensagens de corrida usam o volume e o rádio da UI-06 (RN-46), sem controle próprio.

---

## 4. Telas em detalhe

### UI-07 — Corrida

**Propósito:** ligar e desligar as mensagens de corrida e cada categoria, e entender o que cada uma fala.

**Acesso:** item "Corrida" na navegação lateral, entre "Spotter" e "Voz e idioma".

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-38 | Cartão "Mensagens de corrida" com o interruptor geral. Cartão "Categorias" com quatro interruptores: "Bandeiras e corrida", "Volta e posição", "Gaps", "Pit, combustível e energia". Mudança vale na hora (RN-25) |
| RN-38 | Com o interruptor geral desligado, as categorias ficam desabilitadas (visíveis, sem poder mudar) e mantêm a escolha de cada uma |
| RN-39 | Na primeira abertura depois de atualizar, tudo aparece ligado (valores da migração) |
| RN-41 | A dica de cada categoria diz o que ela fala e em quais sessões (tabela abaixo) |
| RN-37 (escopo) | Dica no cartão geral: "Por enquanto só no Le Mans Ultimate." |

**Textos das categorias (pt-BR; en com a mesma estrutura via `UiText`):**

| Interruptor | Dica |
|---|---|
| Mensagens de corrida | "O spotter fala também da corrida, sem atrapalhar os avisos de carro ao lado. Por enquanto só no Le Mans Ultimate." |
| Bandeiras e corrida | "Amarelas, safety car, bandeira azul, largada, última volta e tempo restante." |
| Volta e posição | "Tempo de volta e delta para a melhor. Na corrida, também a posição." |
| Gaps | "Carro da frente e de trás a cada volta. Só na corrida." |
| Pit, combustível e energia | "Voltas restantes, alertas, box nesta volta e limitador." |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-07.default` | Interruptor geral ligado | Os dois cartões, com as categorias habilitadas e cada uma ligada ou desligada | Derivado do PRD (RN-38) |
| Geral desligado | `UI-07.geralDesligado` | Interruptor geral desligado | Categorias desabilitadas, com a escolha de cada uma preservada | Derivado do PRD (RN-38, CA-33) |
| Migrado | `UI-07.migrado` | Primeira abertura depois de atualizar da versão anterior | Igual ao padrão, com tudo ligado | Derivado do PRD (RN-39, CA-34) |

**Elementos principais:**
- `Page` com título "Corrida" e subtítulo "Mensagens de rádio sobre a corrida".
- `Card` "Mensagens de corrida" com um `ToggleRow` (interruptor geral e dica).
- `Card` "Categorias" com quatro `ToggleRow`.

**Navegação:** navegação lateral, como as demais páginas.

**Observações:**
- As configurações das mensagens de corrida são globais, não entram no perfil por jogo (RN-26), porque só o LMU as tem. Por isso a página não tem o seletor de perfil da UI-04.
- A página não tem "Restaurar padrão": o padrão é tudo ligado, e são cinco interruptores.

---

### UI-02 — Painel (alterações)

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-56 | O cartão "Últimos avisos" passa a listar também as mensagens de corrida faladas, na ordem em que tocaram, com o mesmo formato `HH:mm:ss` mais o texto, e uma marca de corrida que as distingue dos avisos do spotter. Continua com até 6 itens no total |

**Estados novos:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Histórico com corrida | `UI-02.historicoCorrida` | Pelo menos uma mensagem de corrida foi falada | Itens de corrida com a marca e a cor de destaque, intercalados com os do spotter | Derivado do PRD (RN-56, CA-58) |

**Observações:** o texto do histórico é montado na thread da UI a partir do tipo e dos valores da mensagem (por exemplo, posição 5 na classe → "P5 na classe"), nunca na thread de telemetria (ADR-002, ADR-009). Mensagens descartadas (RN-42) não aparecem.

---

### UI-05 — Voz e idioma (alterações)

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-44 | Quando o pacote escolhido não cobre as frases de corrida, uma linha de aviso abaixo da lista de pacotes: "Este pacote não tem as frases de corrida. As mensagens de corrida usam a voz oficial ({nome do pacote oficial})." |

**Estados novos:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Voz reserva na corrida | `UI-05.vozReservaCorrida` | O pacote escolhido não tem alguma chave `race.*` ou de números | A linha de aviso acima, em texto de aviso (não de erro). Some ao escolher um pacote que cobre as frases | Derivado do PRD (RN-44, CA-38) |

---

## 5. Componentes reutilizáveis

Nenhum componente novo. A UI-07 usa `Page`, `Card` e `ToggleRow`. O `ToggleRow` precisa aceitar o estado desabilitado para a `UI-07.geralDesligado`; se ainda não aceitar, isso entra na tarefa da UI-07.

| Componente | Usado em | Mudança |
|---|---|---|
| `ToggleRow` | UI-07 | Estado desabilitado (se ainda não existir) |
| Navegação lateral | Janela (UI-02 a UI-07) | Seis itens, com "Corrida" entre "Spotter" e "Voz e idioma" |
| Item do histórico | UI-02 | Variante de corrida, com marca e cor de destaque |

---

## 6. Fluxo de navegação

```mermaid
flowchart LR
    Tray[UI-01<br/>Menu do tray] -->|abrir configurações / clique| UI02[UI-02<br/>Painel]
    UI02 <--> UI03[UI-03<br/>Jogos]
    UI02 <--> UI04[UI-04<br/>Spotter]
    UI02 <--> UI07[UI-07<br/>Corrida]
    UI02 <--> UI05[UI-05<br/>Voz e idioma]
    UI02 <--> UI06[UI-06<br/>Áudio e rádio]
    UI07 -->|interruptor geral| UI07
```

---

## 7. Cobertura do PRD

### Regras de negócio

| RN | Manifesta em | Status |
|---|---|---|
| RN-37 | UI-07 (dica "só no Le Mans Ultimate") | ⚠️ Regra do detector; na tela, só o escopo |
| RN-38 | UI-07.default, UI-07.geralDesligado | ✅ Coberta |
| RN-39 | UI-07.migrado | ✅ Coberta |
| RN-40 | UI-01 e UI-02 (silenciar e desligar, já existentes) | ✅ Sem mudança de tela |
| RN-41 | UI-07 (dicas das categorias) | ✅ Coberta |
| RN-42, RN-43 | — | ⚠️ Comportamento de fila, sem tela; o efeito aparece no histórico (UI-02.historicoCorrida) |
| RN-44 | UI-05.vozReservaCorrida | ✅ Coberta |
| RN-45, RN-47 a RN-55 | — | ⚠️ Voz e detecção, sem tela; verificadas por teste e pelo roteiro manual |
| RN-46 | UI-06 (sem mudança) | ✅ Usa o volume e o rádio existentes |
| RN-56 | UI-02.historicoCorrida | ✅ Coberta |

### Cenários Gherkin

| CA | Acontece em | Status |
|---|---|---|
| CA-33 | UI-07.default, UI-07.geralDesligado | ✅ Coberto |
| CA-34 | UI-07.migrado | ✅ Coberto |
| CA-35 | UI-01, UI-02 (silenciar, já existente) | ✅ Sem mudança de tela |
| CA-38 | UI-05.vozReservaCorrida | ✅ Coberto (parte de tela) |
| CA-45 | UI-07 (dica de sessões) | ⚠️ Comportamento verificado por teste; a tela só informa |
| CA-58 | UI-02.historicoCorrida | ✅ Coberto |
| CA-36, CA-37, CA-39 a CA-44, CA-46 a CA-57 | — | ⚠️ Sem tela; verificados por teste, replay e roteiro manual |

---

## 8. Lacunas e pendências

| # | Lacuna | Impacto | Decisão necessária |
|---|---|---|---|
| 1 | Sem botão para ouvir um exemplo de cada categoria (como "Ouvir uma frase" na UI-05) | O piloto só descobre como soa na pista | Aceitar, ou acrescentar ao PRD-002 e à UI-07 depois do primeiro teste de voz |
| 2 | A cor de destaque das mensagens de corrida no histórico não está definida | Divergência visual pequena | Escolher na implementação, dentro da paleta, e registrar aqui |
| 3 | O histórico continua com 6 itens no total; com mensagens de corrida, os avisos do spotter saem da lista mais rápido | Pode esconder avisos do spotter | Aceitar, ou aumentar o limite depois de ver numa corrida |

---

## 9. Restrições de interface

- As mesmas da SPEC-UI-001: sem XAML, tema escuro único, textos via `UiText` com paridade pt-BR e en, janela a 4 Hz só aberta (ADR-002, ADR-006).
- O texto do histórico é montado na thread da UI, nunca na de telemetria (ADR-009).
