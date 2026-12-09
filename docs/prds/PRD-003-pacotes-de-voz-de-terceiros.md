# PRD: Pacotes de voz de terceiros

**Cliente/Produto:** RaceSpotter (open source, MIT)
**Autor:** Alexsir-Wolf
**Data:** 2026-12-08
**Status:** Rascunho

> Os IDs continuam a numeração do PRD-002 (RN-37 a RN-56, CA-33 a CA-58). Assim, um `RN-X` ou `CA-XX` citado em plano, commit ou review aponta para um só documento.

---

## 1. Visão geral

Hoje só um desenvolvedor consegue criar um pacote de voz. É preciso compilar o PackTool e rodá-lo na linha de comando, e ele só aceita WAV. Com este PRD, qualquer usuário cria e instala o próprio pacote pela tela "Voz e idioma":
1. exporta o roteiro com as frases do catálogo;
2. grava as frases ou gera os áudios em qualquer fonte (a própria voz, um amigo, um serviço de TTS);
3. escolhe a pasta com os áudios, e o app monta o pacote.

Ele também pode instalar um `.rspack` pronto, que recebeu de outra pessoa, e remover os pacotes que instalou. Os pacotes oficiais continuam CC0 e são os únicos no repositório. Os pacotes de terceiros ficam só na máquina do usuário, e a licença é responsabilidade de quem instala.

## 2. Problema e contexto

**Problema:** o piloto quer uma voz que os pacotes oficiais não têm. Pode ser a voz dele, a de um amigo ou uma voz comercial de TTS, como as do ElevenLabs. Hoje isso exige:
- compilar o PackTool a partir do código;
- converter os áudios para WAV;
- copiar o `.rspack` à mão para `%APPDATA%\RaceSpotter\packs`.

**Contexto atual:**
- O app já carrega todo `.rspack` das pastas de pacotes (`packs` ao lado do executável e `%APPDATA%\RaceSpotter\packs`).
- Uma frase ausente vem de outro pacote do mesmo idioma e, depois, do inglês (RN-14).
- O PackTool já faz roteiro (`script`), montagem (`build`: 48 kHz, corte de silêncio, −16 LUFS, Opus) e validação, mas não é distribuído.
- O projeto só distribui vozes com licença que permita redistribuição (RN-18). O manifesto do pacote não guarda autor, licença nem crédito.

**Impacto de não fazer:** só quem programa personaliza a voz. Quem quer outra voz não tem caminho, e os pacotes da comunidade não existem.

## 3. Objetivo

Permitir que qualquer usuário crie, instale, ouça e remova pacotes de voz feitos com áudios de qualquer fonte, sem linha de comando e sem que esses áudios entrem no repositório.

### Métricas de sucesso

- Um pacote montado pelo app a partir de áudios nomeados pelo roteiro é usado pelo spotter sem nenhum passo fora da janela.
- A montagem não atrasa os avisos do spotter: o p99 do RN-30 se mantém com uma montagem rodando.

## 4. Escopo

### 4.1. Dentro do escopo

- Exportar o roteiro de gravação do catálogo inteiro (spotter e mensagens de corrida) num idioma.
- Montar um pacote dentro do app a partir de uma pasta com áudios WAV ou MP3.
- Pacotes parciais, com as frases que faltam vindo da reserva (RN-14) e a cobertura mostrada na tela.
- Autor, licença e crédito opcionais no manifesto, exibidos na tela.
- Instalar um `.rspack` pronto, remover um pacote de terceiro e abrir a pasta de pacotes.
- Ouvir qualquer frase de qualquer pacote instalado.
- A regra de distribuição: os pacotes oficiais continuam CC0 e o repositório não recebe pacotes de terceiros.

### 4.2. Fora do escopo

- Gravar pelo microfone dentro do app. O usuário grava em qualquer programa e entrega os arquivos.
- Integração com serviços de TTS (ElevenLabs, Azure, Piper). Nada sai da máquina, além da checagem de atualização.
- Loja, catálogo on-line ou compartilhamento de pacotes pelo app. O usuário compartilha o `.rspack` por conta própria.
- Editar um pacote já montado (trocar uma frase). Para isso, o usuário monta o pacote de novo com o mesmo nome.
- Formatos além de WAV e MP3 (OGG, FLAC, M4A).
- Verificar a licença declarada. O app mostra o que o pacote declara e não confere.
- Publicar o PackTool como executável na release. A montagem no app substitui esse uso.

## 5. Personas e usuários impactados

| Persona | Papel | Como interage com a feature |
|---------|-------|----------------------------|
| Piloto | Usuário do app | Exporta o roteiro, monta o pacote com os áudios que produziu, ouve as frases e escolhe o pacote |
| Piloto que recebe um pacote | Usuário do app | Instala um `.rspack` recebido de outra pessoa e confere o crédito e a licença |
| Mantenedor | Publica os pacotes oficiais | Continua usando o PackTool. Os pacotes oficiais seguem a regra do CC0 |

## 7. Fluxos

### 7.1. Fluxo principal: criar um pacote

```mermaid
flowchart TD
    A[Voz e idioma] --> B[Exportar roteiro do idioma]
    B --> C[Usuário grava ou gera os áudios fora do app]
    C --> D[Criar pacote: escolhe a pasta, nome, idioma, tipo, rádio, autor, licença, crédito]
    D --> E[App lê e valida os arquivos]
    E --> F{Algum áudio válido?}
    F -->|Não| G[Erro: nenhum áudio no formato do roteiro]
    F -->|Sim| H[Monta em segundo plano: 48 kHz, corte de silêncio, -16 LUFS, Opus]
    H --> I[Grava o .rspack na pasta de pacotes do usuário]
    I --> J[Relatório: cobertura e arquivos ignorados]
    J --> K[Pacote aparece na lista, marcado como de terceiro]
```

1. Em "Voz e idioma", o usuário exporta o roteiro de um idioma: um CSV com arquivo, chave e frase de cada variação (RN-57).
2. Ele produz os áudios fora do app e salva com o nome do roteiro, em WAV ou MP3 (RN-60).
3. Em "Criar pacote", escolhe a pasta e preenche nome, idioma, tipo (gravação humana ou TTS) e se o áudio já tem efeito de rádio. Autor, licença e crédito são opcionais (RN-59, RN-61).
4. O app monta o pacote em segundo plano, com progresso e cancelamento, sem atrasar o spotter (RN-61, RN-62).
5. Ao terminar, mostra a cobertura e os arquivos ignorados. O pacote entra na lista, já disponível para escolha (RN-63, RN-64).

### 7.2. Outros fluxos

```mermaid
flowchart TD
    A[Adicionar pacote] --> B[Escolhe um .rspack]
    B --> C{Válido?}
    C -->|Não| D[Não copia e mostra o motivo]
    C -->|Sim| E{Mesmo id já instalado?}
    E -->|Oficial| F[Recusa: id reservado]
    E -->|De terceiro| G[Confirma a substituição]
    E -->|Não| H[Copia para a pasta do usuário]
    G --> H
    H --> I[Recarrega os pacotes]
```

- **Instalar um pacote pronto:** valida antes de copiar (RN-65, RN-66).
- **Remover:** só pacotes de terceiros, com confirmação. Se o removido estava escolhido, o app volta para o pacote oficial do idioma (RN-67).
- **Ouvir:** o usuário escolhe o pacote e a frase e toca uma variação (RN-68).

### 7.3. Desvios e erros

- **Pasta sem nenhum áudio no formato do roteiro:** a montagem não começa e o erro diz o formato esperado (RN-60, CA-61).
- **Arquivo ilegível, com chave desconhecida ou longo demais:** é ignorado e listado no relatório; o resto é montado (RN-63, CA-62).
- **Montagem cancelada ou com falha de disco:** nenhum arquivo parcial fica na pasta de pacotes (RN-62, CA-64).
- **Nome que gera o id de um pacote oficial:** a montagem e a instalação recusam (RN-66, CA-67).
- **`.rspack` inválido, grande demais ou com caminho fora do pacote:** não é copiado, e o motivo aparece (RN-65, RN-69, CA-66, CA-70).
- **Pacote de terceiro na pasta com o mesmo id de outro:** só o primeiro é carregado e o conflito vai para o log (RN-66, CA-67).

## 8. Regras de negócio

### Origem e distribuição

- **RN-57:** O roteiro de gravação cobre todas as chaves do catálogo num idioma: spotter, mensagens de corrida e números. Cada linha traz o nome do arquivo (`<chave>_<n>`), a chave e a frase. O app o exporta como CSV em UTF-8.
- **RN-58:** Um pacote é **oficial** quando está na pasta `packs` ao lado do executável e **de terceiro** quando está em `%APPDATA%\RaceSpotter\packs`. Os oficiais continuam com licença que permita redistribuição (RN-18) e são os únicos no repositório. A tela marca os pacotes de terceiros, e a licença deles é responsabilidade de quem instala.
- **RN-59:** O manifesto ganha três campos opcionais: autor, licença e crédito, em texto livre. O app mostra os campos preenchidos e não verifica o conteúdo. Pacotes sem esses campos continuam válidos.

### Montagem

- **RN-60:** A montagem aceita arquivos `<chave>_<n>.wav` e `<chave>_<n>.mp3`, com `n` a partir de 1. O WAV pode ser PCM 16, 24 ou 32 bits ou float32, em qualquer taxa e número de canais. Arquivos com outro nome são ignorados.
- **RN-61:** A montagem segue o mesmo processamento do PackTool: converte para mono e 48 kHz, corta o silêncio das pontas, normaliza a −16 LUFS e codifica em Opus. O usuário informa nome, idioma (dos idiomas do catálogo), tipo (`human` ou `tts`) e se o efeito de rádio já vem no áudio (RN-15, RN-17). O id do pacote é derivado do nome.
- **RN-62:** A montagem roda fora da thread de telemetria e da thread de áudio, em prioridade baixa, mostra o progresso e pode ser cancelada. O pacote é escrito num arquivo temporário e só é movido para a pasta de pacotes quando termina sem erro.
- **RN-63:** Um arquivo que não pode ser lido, cuja chave não existe no catálogo ou que dura mais de 15 segundos depois do corte é ignorado. A montagem continua com o resto. O relatório final lista cada arquivo ignorado com o motivo.
- **RN-64:** Um pacote pode ser parcial. As frases ausentes vêm da reserva (RN-14) e a tela mostra a cobertura do pacote ("42 de 180 frases", e se o spotter está completo). Um pacote sem nenhuma frase válida não é montado.

### Instalação e gestão

- **RN-65:** "Adicionar pacote" valida o `.rspack` (RN-15, RN-69) antes de copiá-lo para a pasta do usuário. Um pacote inválido não é copiado, e a tela mostra o motivo.
- **RN-66:** O id de um pacote é único. Um pacote de terceiro não pode usar o id de um oficial: a montagem e a instalação recusam. Montar ou instalar com o id de outro pacote de terceiro pede confirmação para substituí-lo. Se dois pacotes de terceiros com o mesmo id estiverem na pasta, só o primeiro em ordem alfabética do arquivo é carregado, e o conflito é registrado no log.
- **RN-67:** Só pacotes de terceiros podem ser removidos, sempre com confirmação. Se o pacote removido estava escolhido, o app passa a usar o pacote oficial do mesmo idioma. "Abrir pasta" abre a pasta de pacotes do usuário no Explorer, criando-a se não existir.
- **RN-68:** "Ouvir" toca uma variação de qualquer chave do catálogo, no pacote escolhido na lista, pela fila normal do mixer (RN-16). Uma chave ausente no pacote toca a reserva e a tela indica que veio de outro pacote.

### Segurança

- **RN-69:** Ao carregar, um pacote é recusado quando:
  - um arquivo citado no manifesto tem caminho absoluto ou sai da raiz do pacote (`..`);
  - o `.rspack` passa de 200 MB ou algum arquivo descompactado passa de 10 MB;
  - um clipe decodificado passa de 15 segundos.
  O carregamento de pacotes de terceiros nunca executa nada do pacote: lê só o manifesto e os clipes de áudio.

## 9. Critérios de aceite

```gherkin
Funcionalidade: Pacotes de voz de terceiros

  Cenário [CA-59]: Roteiro exportado cobre o catálogo inteiro
    Dado o catálogo em pt-BR com chaves do spotter, de corrida e de números (RN-57)
    Quando o usuário exporta o roteiro em pt-BR
    Então o CSV em UTF-8 tem uma linha por variação, com arquivo "<chave>_<n>", chave e frase
    E contém chaves com os prefixos "spotter.", "race." e "num."

  Cenário [CA-60]: Pacote montado a partir de WAV e MP3 entra na lista
    Dado uma pasta com "spotter.car_left_1.wav" e "spotter.clear_1.mp3" (RN-60)
    Quando o usuário monta o pacote "Minha voz" em pt-BR, tipo TTS, sem rádio gravado (RN-61)
    Então um .rspack é criado em "%APPDATA%\RaceSpotter\packs"
    E os dois clipes ficam em 48 kHz, mono, Opus, com volume integrado de −16 LUFS ±1
    E o pacote aparece na lista marcado como de terceiro (RN-58)

  Cenário [CA-61]: Pasta sem áudio no formato do roteiro
    Dado uma pasta só com "gravacao1.wav" e "notas.txt" (RN-60)
    Quando o usuário tenta montar o pacote
    Então a montagem não começa
    E o erro informa o formato esperado "<chave>_<n>.wav ou .mp3"

  Cenário [CA-62]: Arquivos inválidos são ignorados e listados
    Dado uma pasta com um WAV válido, um MP3 corrompido, "chave.inexistente_1.wav" e um WAV de 20 s (RN-63)
    Quando o usuário monta o pacote
    Então o pacote é criado só com o WAV válido
    E o relatório lista os outros três arquivos, cada um com o motivo

  Cenário [CA-63]: Montagem não atrasa o spotter
    Dado o spotter ativo recebendo telemetria (RN-62)
    Quando uma montagem de 200 arquivos está rodando
    Então o p99 do tempo do evento à fala continua dentro do RN-30
    E a thread da montagem roda em prioridade abaixo do normal

  Cenário [CA-64]: Cancelamento não deixa pacote parcial
    Dado uma montagem em andamento (RN-62)
    Quando o usuário cancela
    Então nenhum .rspack novo aparece na pasta de pacotes
    E o arquivo temporário é apagado

  Esquema do Cenário [CA-65]: Cobertura do pacote parcial
    Dado um pacote em pt-BR com <frases> das <total> variações do catálogo (RN-64)
    E o spotter <spotter>
    Quando o usuário vê o pacote na lista
    Então o detalhe mostra "<frases> de <total> frases"
    E a indicação do spotter é "<indicacao>"

    Exemplos:
      | frases | total | spotter    | indicacao           |
      | 180    | 180   | completo   | completo            |
      | 42     | 180   | completo   | spotter completo    |
      | 10     | 180   | incompleto | spotter incompleto  |

  Cenário [CA-66]: Pacote pronto inválido não é instalado
    Dado um .rspack sem "pack.json" (RN-65)
    Quando o usuário adiciona o pacote
    Então o arquivo não é copiado para a pasta de pacotes
    E a tela mostra "Pacote inválido: pack.json ausente"

  Cenário [CA-67]: Id de pacote oficial é reservado
    Dado o pacote oficial com id "ptbr-piper-faber" instalado (RN-66)
    Quando o usuário adiciona um .rspack de terceiro com id "ptbr-piper-faber"
    Então a instalação é recusada com "Este id pertence a um pacote oficial"
    E o pacote oficial continua carregado

  Cenário [CA-68]: Substituir pacote de terceiro pede confirmação
    Dado um pacote de terceiro "user-minha-voz" instalado (RN-66)
    Quando o usuário monta outro pacote com o nome "Minha voz"
    Então o app pede confirmação para substituir
    E, se o usuário cancela, o pacote instalado não muda

  Cenário [CA-69]: Remover o pacote escolhido volta para o oficial
    Dado o pacote de terceiro "Minha voz" em pt-BR escolhido (RN-67)
    Quando o usuário remove o pacote e confirma
    Então o arquivo é apagado da pasta do usuário
    E o pacote escolhido passa a ser o oficial em pt-BR
    E a opção de remover não aparece nos pacotes oficiais

  Esquema do Cenário [CA-70]: Pacote perigoso é recusado
    Dado um .rspack de terceiro com <problema> (RN-69)
    Quando o app carrega os pacotes
    Então o pacote é recusado e o motivo vai para o log
    E os outros pacotes carregam normalmente

    Exemplos:
      | problema                                         |
      | um clipe citado como "..\..\outro.opus"          |
      | um clipe citado com caminho absoluto "C:\a.opus" |
      | um arquivo que descompactado passa de 10 MB      |
      | um clipe que decodificado dura 16 s              |

  Cenário [CA-71]: Ouvir uma frase ausente toca a reserva
    Dado o pacote de terceiro "Minha voz" sem a chave "spotter.three_wide" (RN-68)
    Quando o usuário ouve "spotter.three_wide" nesse pacote
    Então toca uma variação do pacote oficial em pt-BR
    E a tela indica que a frase veio de outro pacote

  Cenário [CA-72]: Autor, licença e crédito aparecem quando declarados
    Dado um pacote com autor "Fulano", licença "Uso pessoal" e crédito "Voz: elevenlabs.io" (RN-59)
    Quando o usuário vê o pacote na lista
    Então os três campos aparecem no detalhe do pacote
    E um pacote sem esses campos carrega normalmente, sem os textos
```

## 11. Integrações e dados

### 11.1. Sistemas envolvidos

- Sistema de arquivos local: a pasta escolhida pelo usuário (só leitura) e `%APPDATA%\RaceSpotter\packs` (escrita).
- Decodificador de MP3 em C# puro, embutido no app (NLayer, ADR-010). Não depende do Windows.

### 11.2. Dados consumidos

- Os áudios WAV e MP3 da pasta escolhida.
- Os `.rspack` escolhidos em "Adicionar pacote".
- O catálogo de frases, para o roteiro e para validar as chaves.

### 11.3. Dados produzidos / persistidos

- `.rspack` em `%APPDATA%\RaceSpotter\packs`, com os campos opcionais novos no `pack.json` (RN-59).
- O CSV do roteiro, onde o usuário escolher.
- Nenhum dado sai da máquina.

## 13. Arquitetura técnica

```mermaid
flowchart LR
    UI[App: Voz e idioma] --> RT[Runtime: estado da tela e gestão de pacotes]
    RT --> B[Montagem: decodificar, normalizar, Opus]
    B --> FS[(%APPDATA%\RaceSpotter\packs)]
    RT --> L[Audio: VoicePack.Load com validação]
    L --> FS
```

A montagem sai do PackTool e passa a ser uma biblioteca usada pelo app e pelo PackTool, para os dois gerarem o mesmo pacote. O ADR-010 decide onde ela mora (Audio), o decodificador de MP3 (NLayer) e que o manifesto continua no formato 1.

## 14. Restrições e premissas

- **Restrição:** a montagem roda fora do caminho crítico. O caminho crítico continua com 0 B por frame (RN-34).
- **Restrição:** o app continua em NativeAOT. A montagem não pode exigir recurso incompatível com trimming.
- **Premissa:** o usuário tem o direito de usar os áudios que fornece. O app não verifica licença.

## 15. Riscos e dependências

| Tipo | Descrição | Mitigação / Plano |
|------|-----------|-------------------|
| Risco | A montagem no app aumenta o tamanho do binário (normalização LUFS, codificador Opus, MP3) | Medir o tamanho do publish antes e depois. O decodificador de MP3 (NLayer) é pequeno e sem dependências (ADR-010) |
| Risco | Um `.rspack` malicioso explora o carregamento (zip bomb, caminho fora da raiz) | Limites e validação de caminho (RN-69), com testes de pacote hostil (CA-70) |
| Risco | Usuário distribui um pacote com voz sem licença | A licença é responsabilidade de quem instala (RN-58); o repositório nunca recebe pacotes de terceiros |
| Risco | A montagem pesa na CPU durante a corrida | Prioridade baixa e medição do p99 com montagem rodando (CA-63) |
| Dependência | Chaves de corrida e de números do PRD-002 no catálogo | O roteiro cobre o que o catálogo tiver; sem o PRD-002 integrado, o roteiro tem só o spotter |

## 16. Questões em aberto

- [x] Onde mora a montagem, como decodificar MP3 em NativeAOT e se o manifesto muda de formato — *resolvido no ADR-010: no Audio, com NLayer, formato 1 com campos opcionais*
- [ ] Teto para a quantidade de clipes ou para a duração somada de um pacote: um pacote pequeno pode citar o mesmo clipe milhares de vezes e esgotar a memória no carregamento (R-07 da REVIEW-T-01-PLAN-003-2026-12-08) — *responsável: Alexsir-Wolf*
- [ ] Desenho da seção de gestão de pacotes em "Voz e idioma" e da janela de montagem — *responsável: SPEC-UI-003*

## 17. Referências

- PRD-001 (RN-13 a RN-19: pacotes, reserva e PackTool) e PRD-002 (chaves de corrida e números)
- `tools/RaceSpotter.PackTool/Program.cs` (`script`, `build`, `validate`)
- `src/RaceSpotter.Audio/Packs/VoicePack.cs` e `VoicePackManifest.cs`
