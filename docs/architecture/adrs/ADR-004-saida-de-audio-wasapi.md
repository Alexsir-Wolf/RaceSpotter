# ADR-004: saída de áudio WASAPI própria com COM gerado em compilação

- **Status:** aceito
- **Data:** 2026-11-30
- **Tarefa:** T-16 do PLAN-001 (antiga T030, spike S-01)
- **Resumo na proposta:** `docs/architecture/proposta-arquitetural.md`, seção 5

## Contexto

O app é publicado com NativeAOT e `BuiltInComInteropSupport=false` (RNF-08/09). A saída de áudio precisa:
- de latência baixa, com interrupção da fala atual em ≤ 10 ms (RNF-07);
- de não alocar memória durante a reprodução (RNF-05).

O plano previa comparar o NAudio com um interop próprio.

## Decisão

Implementar a saída WASAPI no próprio projeto (`RaceSpotter.Audio/Windows`) com `[GeneratedComInterface]`:
- **Modo:** shared mode, orientado a evento.
- **Formato:** o mix format do dispositivo (float32).
- **Thread:** de render própria, com prioridade MMCSS "Pro Audio".

O NAudio não foi adotado:
- **Interop incompatível:** a saída WASAPI dele usa interop COM clássico (`[ComImport]` e RCWs criados pelo runtime), que o NativeAOT não suporta. Ele exigiria religar `BuiltInComInteropSupport`, e isso não funciona no AOT.
- **Pouco para aproveitar:** só usaríamos o equivalente a ~4 interfaces COM (enumerador de dispositivos, dispositivo, `IAudioClient` e `IAudioRenderClient`). O resto (mixer, efeitos, decodificação) já é nosso por causa das exigências de zero alocação.

## Consequências

- **Positivas:**
  - zero dependência nativa ou de terceiros no caminho do áudio;
  - compatível com AOT e trimming, com verificação na CI;
  - controle total do buffer e da thread.
- **Negativas:**
  - precisamos manter o interop (ordem da vtable, `HRESULT`s);
  - sem troca automática de dispositivo. O `AudioOutputController` (Runtime) abre a saída no dispositivo escolhido em `settings.json` (`audioDeviceId`, RN-29) ou no padrão do Windows. Se o escolhido sumir ou falhar, usa o padrão e avisa na página Áudio e rádio; uma checagem a cada 2 s reabre a saída se ela parar (o render loop marca `Fault` quando o `GetCurrentPadding` falha) ou se o escolhido voltar (T-19). Se o padrão do Windows mudar com a saída aberta, ela continua no dispositivo antigo até ele sumir.
- **Melhoria futura:** usar `IAudioClient3::InitializeSharedAudioStream` com o período mínimo do dispositivo (ex.: 2,67 ms) quando disponível, para reduzir ainda mais a latência.

## Verificação

- O `audioprobe` (`tools/RaceSpotter.AudioProbe`) abre o dispositivo padrão, mede o período, o buffer e a latência de interrupção, e é publicado com AOT na CI.
