# Miracast no receptor: o que sabemos e o que falta conferir

O Android espelha no receptor por Miracast, pela API
`Windows.Media.Miracast.MiracastReceiver`, dentro da própria janela (vídeo por
composição). Este documento separa o que já foi visto funcionando do que
ainda não foi conferido com um celular.

## Visto em 2026-12-03

Teste descartável (WinForms, .NET 10, sem empacotar, sem o recurso "Tela sem
fio" do Windows), num Alienware m15 com Wi-Fi Intel, com um Samsung Galaxy
S26 Ultra pelo Smart View:

- `GetStatus()` responde `WiFiStatus = MiracastSupported`;
  `DisconnectAllAndApplySettingsAsync` e `StartAsync` devolvem `Success`.
- `CreateSession(null)` aceita o `CoreApplicationView` nulo.
- Com `AuthorizationMethod.None`, o Samsung achou o PC, conectou e o vídeo
  apareceu uns 5 s depois (`ConnectionCreated`, `MediaSourceCreated`,
  `MediaOpened`).
- O compartilhamento de janela do Chrome captura o vídeo e acompanha o
  celular girando.

## Visto em 2026-12-05, com o pacote da Store (0.2.0.0)

Receptor instalado pela Microsoft Store (público privado), no mesmo PC, com o
Samsung pelo Smart View:

- O PC aparece no Samsung como "Conexão Tech (ALIENWARE-M15)": o
  `FriendlyName` é o mesmo do AirPlay (`Argumentos.NomeNoIphone`), com o nome
  do computador (`Environment.MachineName`) entre parênteses.
- O Samsung pediu o código da janela: **8 dígitos**. O caminho do PIN
  (`PinDisplayRequired`, `e.Pin` no `ConnectionCreated`) funciona com ele, então
  o Samsung nunca chega ao "Permitir".
- O vídeo aparece na janela e gira junto com o celular.
- O Windows não perguntou nada sobre o firewall.
- A janela "Celular — Conexão Tech" compartilhada numa chamada mostra o
  Samsung.

Ainda sem conferência: o caminho "Permitir" (aparelho sem PIN), o segundo
celular, o iPhone com o Android na janela e a medida de perda e jitter da
chamada (itens 2, 3 e 5 abaixo).

## Não conferido

A sondagem com o celular (PIN, aprovação na janela, nome, firewall, efeito na
chamada) não foi feita: o Controle Inteligente de Aplicativos do PC de
desenvolvimento bloqueia qualquer programa recém-compilado, e desligá-lo não
é uma opção. A primeira conferência com o Samsung é com o pacote da Store
(assinado por ela). Até lá, valem as decisões abaixo.

| Pergunta                                  | Decisão até a conferência                                                                                                                                                                                                                  |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `LigarAoAbrir`                            | **sim**: a sessão Miracast liga com a janela. A medida da chamada (perda e jitter pelo `getStats`, transportes A e B) passa para a validação antes do envio à Store; se escutar piorar a chamada, entra o botão "Receber Android". |
| O PIN chega em `ConnectionCreated`?        | Esperado: `e.Pin` preenchido com `PinDisplayRequired`. Vazio conta como "aparelho sem PIN".                                                                                                                                              |
| Assinatura de "aparelho sem PIN"          | A tentativa termina (`Disconnected`) sem `ConnectionCreated` com PIN e sem `MediaSourceCreated`, e não fomos nós que recusamos: a próxima tentativa passa a pedir "Permitir" na janela.                                                  |
| Aceitar em `ConfirmConnection`            | Pegar o `GetDeferral()` no `ConnectionCreated` e concluí-lo no clique em Permitir.                                                                                                                                                       |
| Recusar em `ConfirmConnection`            | `Connection.Disconnect(MiracastReceiverDisconnectReason.Finished)` e depois concluir o adiamento.                                                                                                                                        |
| Segundo celular                           | `MaxSimultaneousConnections = 1` e `AllowConnectionTakeover = false`; se mesmo assim chegar outra conexão com um celular na janela, o código a desconecta.                                                                                |
| Nome na lista do Samsung                  | `FriendlyName` = o mesmo do AirPlay, "Conexão Tech (<computador>)". Conferir o que aparece.                                                                                                                                               |
| Firewall                                  | O manifesto ganha regra para o `ReceptorIphone.exe` (hoje só o `uxplay.exe` tem). Conferir se o Windows pergunta algo com o pacote instalado.                                                                                            |

## A conferir com o pacote da Store

1. Samsung com PIN: código certo, código errado, cancelar no celular.
2. Se o Samsung não pedir PIN: a janela passa a "Permitir"; testar Permitir,
   Recusar e deixar vencer (60 s).
3. Segundo Android com um espelhando, e iPhone com Android espelhando.
4. Nome mostrado no Samsung e pergunta de firewall.
5. Numa chamada real, A e B: perda e jitter do áudio recebido sem o
   receptor, com ele aberto e com o Samsung espelhando.
