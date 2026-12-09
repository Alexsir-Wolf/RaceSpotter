# SPEC-UI-003: Pacotes de voz de terceiros

> **PRD de referência:** `docs/prds/PRD-003-pacotes-de-voz-de-terceiros.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-006, ADR-010)
> **Modo:** Híbrido. A página Voz e idioma vem da SPEC-UI-001 (ingestão do app); as alterações e a tela nova são especificadas aqui.
> **Artefato visual:** nenhum novo. As telas usam os componentes do `src/RaceSpotter.App/Ui/UiKit.cs` e o padrão visual já aprovado na SPEC-UI-001.
> **Fidelidade:** especificação estrutural sobre o UiKit existente (estrutura, campos, estados e textos), sem protótipo visual novo.
> **Autor:** Alexsir-Wolf
> **Data:** 2026-12-08
> **Status:** Rascunho

Os IDs das telas continuam a numeração da SPEC-UI-002 (UI-01 a UI-07).

---

## 1. Contexto de interface

**Arquétipo, dispositivo e stack:** os mesmos da SPEC-UI-001 (app de tray com janela de configurações, Avalonia 12 em código, ADR-006).

**Origem das informações deste documento:**

| Fonte | O que veio dela |
|---|---|
| SPEC-UI-001 e código (`src/RaceSpotter.App/Pages/SettingsPages.cs`) | Página Voz e idioma atual: idioma da interface, lista de pacotes e "Ouvir uma frase" com 5 botões fixos |
| PRD-003 | Roteiro, montagem, cobertura, licença, instalação, remoção e "Ouvir" (RN-57 a RN-69) |
| Usuário (2026-12-08) | Gestão de pacotes em Voz e idioma: adicionar, remover, abrir pasta e ouvir |
| Decisão desta spec (recomendação, sem protótipo) | A criação do pacote abre como tela própria dentro da área de conteúdo, com "Voltar". As confirmações aparecem na própria tela, sem janela modal |

---

## 2. Tokens de design

Sem tokens novos. Ver `src/RaceSpotter.App/Ui/Palette.cs`. A marca "De terceiro" usa o texto secundário (`TextMuted`), e os avisos usam a cor de aviso que a `UI-05.vozReservaCorrida` (SPEC-UI-002) definir.

---

## 3. Inventário de telas

| ID | Nome | Acesso | Persona | RN | CA |
|----|------|--------|---------|----|----|
| UI-05 | Voz e idioma (alterada) | Janela → Voz e idioma | Piloto | RN-57, RN-58, RN-59, RN-64 a RN-68 | CA-59, CA-65 a CA-69, CA-71, CA-72 |
| UI-08 | Criar pacote | Voz e idioma → "Criar pacote a partir de pasta" | Piloto | RN-58, RN-60 a RN-64, RN-66 | CA-60 a CA-64, CA-68 |

Telas sem mudança: UI-01 (tray), UI-02 (Painel), UI-03 (Jogos), UI-04 (Spotter), UI-06 (Áudio e rádio) e UI-07 (Corrida).

---

## 4. Telas em detalhe

### UI-05 — Voz e idioma (alterações)

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-58 | Cada pacote na lista mostra a marca "Oficial" ou "De terceiro" ao lado do nome |
| RN-64 | O detalhe do pacote ganha a cobertura: "42 de 180 frases · spotter completo" (ou "· spotter incompleto"). Um pacote completo mostra "Todas as frases" |
| RN-59 | Quando o pacote declara autor, licença ou crédito, uma terceira linha mostra "Autor: … · Licença: … · Crédito: …", só com os campos preenchidos |
| RN-67 | Pacotes de terceiros têm o botão "Remover". Ao clicar, a linha vira a confirmação "Remover {nome}? O arquivo será apagado." com "Remover" e "Cancelar" |
| RN-65, RN-66 | Cartão "Gerenciar pacotes" com "Adicionar pacote (.rspack)", que abre o seletor de arquivo. O resultado aparece numa linha abaixo dos botões |
| RN-67 | "Abrir pasta de pacotes" no mesmo cartão, com o caminho da pasta do usuário como dica |
| RN-57 | Cartão "Criar um pacote", com o seletor de idioma do roteiro, o botão "Exportar roteiro" (abre o seletor para salvar o CSV) e o botão "Criar pacote a partir de pasta", que abre a UI-08 |
| RN-68 | "Ouvir uma frase" ganha dois seletores: pacote (começa no escolhido) e frase (todas as chaves do catálogo, mostradas pelo texto no idioma da interface, agrupadas por "Spotter", "Corrida" e "Números"), mais o botão "Tocar". Os 5 botões rápidos continuam abaixo |
| RN-68 | Quando a frase tocada veio da reserva, a linha "Esta frase não está no pacote. Tocou a de {nome do pacote}." aparece abaixo do botão |

**Estados novos:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Confirmar remoção | `UI-05.confirmarRemocao` | Clique em "Remover" num pacote de terceiro | A linha do pacote vira a confirmação, com "Remover" e "Cancelar". Os outros pacotes continuam clicáveis | Derivado do PRD (RN-67, CA-69) |
| Pacote instalado | `UI-05.pacoteInstalado` | "Adicionar pacote" terminou sem erro | "Pacote {nome} instalado." e o pacote na lista, sem trocar o escolhido | Derivado do PRD (RN-65) |
| Instalação recusada | `UI-05.instalacaoRecusada` | `.rspack` inválido ou com id de pacote oficial | "Pacote inválido: {motivo}" ou "Este id pertence a um pacote oficial", em texto de erro. Nada é copiado | Derivado do PRD (RN-65, RN-66, CA-66, CA-67) |
| Confirmar substituição | `UI-05.confirmarSubstituicao` | O `.rspack` tem o id de um pacote de terceiro já instalado | "Já existe o pacote {nome} ({versão}). Substituir?" com "Substituir" e "Cancelar" | Derivado do PRD (RN-66) |
| Frase da reserva | `UI-05.fraseReserva` | A frase tocada em "Ouvir" não está no pacote escolhido no seletor | A linha que indica de qual pacote veio | Derivado do PRD (RN-68, CA-71) |
| Recarregando | `UI-05.recarregando` | Depois de instalar, remover ou montar, enquanto os pacotes carregam | A lista mostra "Carregando pacotes…" e os botões de gestão ficam desabilitados | Derivado da arquitetura (ADR-010, recarga em segundo plano) |

**Elementos principais (ordem na página):**
1. `Card` sem título: idioma da interface (sem mudança).
2. `Card` "Pacotes instalados": lista com marca, cobertura, licença e "Remover".
3. `Card` "Ouvir uma frase": seletores de pacote e frase, "Tocar" e os 5 botões rápidos.
4. `Card` "Gerenciar pacotes": "Adicionar pacote (.rspack)" e "Abrir pasta de pacotes".
5. `Card` "Criar um pacote": dica "Grave ou gere as frases do roteiro em qualquer programa e salve cada uma com o nome indicado, em WAV ou MP3.", seletor de idioma, "Exportar roteiro" e "Criar pacote a partir de pasta".

**Observações:**
- A remoção do pacote escolhido troca para o oficial do idioma (RN-67). A lista destaca o novo escolhido depois da recarga.
- O estado `UI-05.semPacotes` da SPEC-UI-001 passa a citar só a pasta do usuário e a mostrar os cartões "Gerenciar pacotes" e "Criar um pacote".

---

### UI-08 — Criar pacote

**Propósito:** montar um pacote de voz a partir de uma pasta de áudios, sem linha de comando.

**Acesso:** botão "Criar pacote a partir de pasta" na UI-05. Abre na área de conteúdo, com "← Voltar para Voz e idioma" no topo. A navegação lateral continua marcando "Voz e idioma".

**Regras que se manifestam:**

| Regra | Como aparece na tela |
|---|---|
| RN-60 | Campo "Pasta dos áudios" com "Escolher…" (seletor de pasta) e a dica "Arquivos com o nome do roteiro: spotter.car_left_1.wav ou .mp3" |
| RN-61 | "Nome" (obrigatório), "Idioma" (idiomas do catálogo, começa no idioma da interface), "Tipo" ("Gravação humana" ou "TTS neural") e o interruptor "O áudio já tem efeito de rádio" |
| RN-59 | Seção "Créditos (opcional)": "Autor", "Licença" e "Crédito", com a dica "Aparecem para quem usar o pacote. O RaceSpotter não verifica a licença." |
| RN-58 | Dica abaixo do botão: "O pacote fica só neste computador, em {pasta do usuário}." |
| RN-62 | Durante a montagem: barra de progresso, "{n} de {total} arquivos" e "Cancelar". O formulário fica desabilitado |
| RN-63, RN-64 | No fim: cobertura ("42 de 180 frases · spotter completo") e a lista "Arquivos ignorados" com nome e motivo |
| RN-66 | Nome que gera o id de um pacote oficial: erro no campo "Nome", e "Criar pacote" desabilitado. Nome de um pacote de terceiro existente: confirmação antes de montar |

**Estados:**

| Estado | ID | Quando ocorre | O que o usuário vê | Origem |
|---|---|---|---|---|
| Padrão | `UI-08.default` | Ao abrir | Formulário vazio, "Criar pacote" desabilitado até haver pasta e nome | Derivado do PRD (RN-60, RN-61) |
| Nome reservado | `UI-08.nomeReservado` | O nome gera o id de um pacote oficial | "Este nome é de um pacote oficial. Escolha outro." no campo, e "Criar pacote" desabilitado | Derivado do PRD (RN-66, CA-67) |
| Sem áudios | `UI-08.semArquivos` | A pasta não tem nenhum arquivo no formato do roteiro | "Nenhum áudio no formato do roteiro (<chave>_<n>.wav ou .mp3) nesta pasta." A montagem não começa | Derivado do PRD (RN-60, CA-61) |
| Confirmar substituição | `UI-08.confirmarSubstituicao` | O nome gera o id de um pacote de terceiro instalado | "Já existe o pacote {nome}. Substituir?" com "Substituir" e "Cancelar" | Derivado do PRD (RN-66, CA-68) |
| Montando | `UI-08.montando` | Montagem em andamento | Barra de progresso, contador e "Cancelar". Sair da tela não interrompe; ao voltar, o progresso continua visível | Derivado do PRD (RN-62, CA-63) |
| Concluído | `UI-08.concluido` | Montagem terminou | "Pacote {nome} criado.", cobertura, arquivos ignorados (se houver), "Usar este pacote" e "Voltar" | Derivado do PRD (RN-63, RN-64, CA-60, CA-62, CA-65) |
| Cancelado | `UI-08.cancelado` | O usuário cancelou | "Montagem cancelada. Nenhum pacote foi criado." e o formulário preenchido de novo | Derivado do PRD (RN-62, CA-64) |
| Falha | `UI-08.falha` | Erro de disco ou nenhum arquivo válido depois de ler todos | "Não foi possível criar o pacote: {motivo}", a lista de arquivos ignorados e o formulário preenchido | Derivado do PRD (RN-62, RN-64) |

**Elementos principais:**
- `Page` com título "Criar pacote" e subtítulo "Monte um pacote de voz com os seus áudios".
- `Card` "Áudios": pasta e dica do formato.
- `Card` "Pacote": nome, idioma, tipo e o `ToggleRow` do rádio.
- `Card` "Créditos (opcional)": autor, licença e crédito.
- `PrimaryButton` "Criar pacote"; durante a montagem, o cartão de progresso substitui o botão.

**Observações:**
- Uma montagem por vez. Com uma montagem rodando, "Criar pacote a partir de pasta" na UI-05 abre a UI-08 já em `UI-08.montando`.
- Fechar a janela não cancela a montagem: ela é do Runtime (ADR-010). Ao reabrir, a UI-08 mostra o estado atual.

---

## 5. Componentes reutilizáveis

| Componente | Usado em | Mudança |
|---|---|---|
| `TextRow` (rótulo, campo de texto, dica, erro) | UI-08 | Novo no `UiKit`. Hoje não há campo de texto nas páginas |
| `ChoiceRow` (rótulo e `ComboBox`) | UI-05, UI-08 | Novo no `UiKit`, extraído do seletor de idioma e do de dispositivo que já existem |
| `InlineConfirm` (pergunta, botão de ação e "Cancelar") | UI-05, UI-08 | Novo no `UiKit`, para confirmar sem janela modal |
| `ProgressRow` (barra, contador e "Cancelar") | UI-08 | Novo no `UiKit` |
| Item da lista de pacotes | UI-05 | Ganha a marca, a cobertura, a linha de créditos e o "Remover" |
| `ToggleRow`, `Card`, `Page`, `PrimaryButton`, `SecondaryButton` | UI-05, UI-08 | Sem mudança |

---

## 6. Fluxo de navegação

```mermaid
flowchart LR
    UI05[UI-05<br/>Voz e idioma] -->|Criar pacote a partir de pasta| UI08[UI-08<br/>Criar pacote]
    UI08 -->|Voltar / Usar este pacote| UI05
    UI05 -->|Remover| C1[UI-05.confirmarRemocao]
    C1 -->|Remover / Cancelar| UI05
    UI05 -->|Adicionar pacote| P{válido?}
    P -->|não| E[UI-05.instalacaoRecusada]
    P -->|id existente| C2[UI-05.confirmarSubstituicao]
    P -->|sim| OK[UI-05.pacoteInstalado]
```

---

## 7. Cobertura do PRD

### Regras de negócio

| RN | Manifesta em | Status |
|---|---|---|
| RN-57 | UI-05 (cartão "Criar um pacote", "Exportar roteiro") | ✅ Coberta |
| RN-58 | UI-05 (marca "Oficial" / "De terceiro"), UI-08 (dica da pasta) | ✅ Coberta |
| RN-59 | UI-05 (linha de créditos), UI-08 (seção "Créditos") | ✅ Coberta |
| RN-60 | UI-08.default, UI-08.semArquivos | ✅ Coberta |
| RN-61 | UI-08.default (campos) | ✅ Coberta; o processamento é verificado por teste |
| RN-62 | UI-08.montando, UI-08.cancelado, UI-08.falha | ✅ Coberta |
| RN-63 | UI-08.concluido (arquivos ignorados) | ✅ Coberta |
| RN-64 | UI-05 (cobertura na lista), UI-08.concluido | ✅ Coberta |
| RN-65 | UI-05.pacoteInstalado, UI-05.instalacaoRecusada | ✅ Coberta |
| RN-66 | UI-05.instalacaoRecusada, UI-05.confirmarSubstituicao, UI-08.nomeReservado, UI-08.confirmarSubstituicao | ✅ Coberta |
| RN-67 | UI-05.confirmarRemocao, "Abrir pasta de pacotes" | ✅ Coberta |
| RN-68 | UI-05 ("Ouvir uma frase"), UI-05.fraseReserva | ✅ Coberta |
| RN-69 | — | ⚠️ Regra de carregamento; o pacote recusado na pasta só vai para o log. Na instalação, aparece em UI-05.instalacaoRecusada |

### Cenários Gherkin

| CA | Acontece em | Status |
|---|---|---|
| CA-59 | UI-05 ("Exportar roteiro") | ✅ Coberto (conteúdo do CSV verificado por teste) |
| CA-60 | UI-08.concluido | ✅ Coberto |
| CA-61 | UI-08.semArquivos | ✅ Coberto |
| CA-62 | UI-08.concluido | ✅ Coberto |
| CA-63 | UI-08.montando | ⚠️ A tela só mostra o progresso; a latência é medida fora dela |
| CA-64 | UI-08.cancelado | ✅ Coberto |
| CA-65 | UI-05 (cobertura na lista) | ✅ Coberto |
| CA-66 | UI-05.instalacaoRecusada | ✅ Coberto |
| CA-67 | UI-05.instalacaoRecusada, UI-08.nomeReservado | ✅ Coberto |
| CA-68 | UI-08.confirmarSubstituicao | ✅ Coberto |
| CA-69 | UI-05.confirmarRemocao | ✅ Coberto |
| CA-70 | — | ⚠️ Sem tela (log); verificado por teste |
| CA-71 | UI-05.fraseReserva | ✅ Coberto |
| CA-72 | UI-05 (linha de créditos) | ✅ Coberto |

---

## 8. Lacunas e pendências

| # | Lacuna | Impacto | Decisão necessária |
|---|---|---|---|
| 1 | Um pacote de terceiro recusado ao carregar (CA-70) só aparece no log, como o `UI-05.pacoteInvalido` da SPEC-UI-001 | O usuário não sabe por que o pacote sumiu | Aceitar, ou mostrar os pacotes recusados na lista com o motivo |
| 2 | O seletor de frases tem todas as chaves do catálogo (centenas, com os números) | Lista longa | Agrupar por categoria (decidido) e avaliar uma busca depois do primeiro uso |
| 3 | A UI-08 abre como tela própria na área de conteúdo, decisão desta spec sem protótipo | Pode divergir do que o usuário imagina | Confirmar na review da SPEC ou na primeira tarefa de interface |

---

## 9. Restrições de interface

- As mesmas da SPEC-UI-001: sem XAML, tema escuro único, textos via `UiText` com paridade pt-BR e en, janela a 4 Hz só aberta (ADR-002, ADR-006).
- Seletores de arquivo e pasta pelo `StorageProvider` do Avalonia, compatível com NativeAOT.
- A montagem nunca roda na thread da UI: a tela só lê o progresso publicado pelo Runtime (ADR-010).
