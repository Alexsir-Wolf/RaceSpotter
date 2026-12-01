# Backlog de specs

Ideias aprovadas para depois da 0.1.0. Cada uma vira uma spec própria (spec → plano → tarefas) antes de qualquer código.

## Spec 002: mensagens de corrida (proposta)

O RaceSpotter passaria a falar também sobre a corrida, não só sobre carro ao lado, como o rádio do próprio jogo faz. Tudo com as nossas frases e vozes: os áudios dos jogos não podem ser reutilizados.

| Categoria | Exemplos | Dado no LMU (`LMU_Data`) |
|---|---|---|
| Tempo de volta | "1 minuto, 32 e 4. Melhor volta!" · "Três décimos mais lento" | `mLastLapTime`, `mBestLapTime`, setores |
| Posição | "P5." · "Ganhou uma posição!" | `mPlace`, posição na classe |
| Gaps | "Carro da frente a 1,2 s." | `mTimeGapCarAhead/Behind` |
| Bandeiras | "Amarela no setor 2." · "Safety car!" · "Verde!" | `mSectorFlag`, `mYellowFlagState`, `mGamePhase` |
| Corrida | "Última volta!" · "Faltam 10 minutos." | voltas e tempo restante, luzes de largada |
| Pit | "Box nesta volta." · "Limitador!" | estado do pit, limitador |
| Combustível e energia | "Combustível para 3 voltas." | `mFuel`, bateria, energia virtual |

**Pontos técnicos já identificados:**
- **Leitor de números em pt-BR**, com regras de "e" e de gênero ("um minuto", "trinta e dois e quatro"), mais os áudios de números gerados com a voz do pacote.
- **Prioridades:** o spotter continua interrompendo tudo, e as mensagens de corrida usam a fila normal do mixer.
- **Referência do que o jogo fala:** a lista de eventos do pacote de comentários do LMU (`Installed/Commentary/.../CommentaryEnglish-USA.mas`), só os nomes, sem reutilizar áudio.

## Outros

- **Achados do teste da 0.1.0 no LMU:**
  - O Painel mostra "Conectado" com 0 Hz no menu do jogo. Mostrar "Jogo aberto, aguardando sessão".
  - Ao conectar no menu, os eventos `LMU_Data_*` ainda não existem e não são reabertos depois, então a leitura cai para polling a cada 10 ms. Reabrir os eventos quando surgirem.
  - O app fica em ~265 MB de memória (176 MB privados) no tray depois de abrir a janela. Investigar: liberar a janela ao fechar e medir partindo só do tray.
- Escolha do dispositivo de saída de áudio (T051).
- Perfis de configuração por jogo (T052).
- Adaptadores AMS2, ACC e iRacing (T022, T023 e T025), que dependem dos layouts oficiais.
