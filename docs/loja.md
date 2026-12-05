# Microsoft Store: textos do envio

Produto no Partner Center: **Receptor de Tela Conexão Tech**, Store ID
`9NSJ2S8H9BZB`. Identidade do pacote nas variáveis do repositório
(`RECEPTOR_IDENTIDADE`, `RECEPTOR_PUBLICADOR`, `RECEPTOR_NOME_PUBLICADOR`). O
MSIX sai como artefato `msix` do workflow `release`.

## Preços e disponibilidade

- Preço: gratuito.
- Visibilidade: **público privado**, sempre (decisão de 2026-12-03): só as
  contas do grupo "Testadores Conexão Tech" instalam.

## Propriedades

- Categoria: Utilitários e ferramentas (ou Produtividade).
- Política de privacidade:
  https://github.com/conexao-bit/receptor-iphone/blob/main/PRIVACIDADE.md
- Site: https://conexaotech.com/
- Contato de suporte: conexao@conexaotech.com

## Listagem (Português, Brasil)

**Descrição**

Mostre a tela do iPhone, do iPad ou do Android no computador, sem cabo, para
compartilhar numa chamada de vídeo.

O Receptor de Tela Conexão Tech recebe o espelhamento de tela do iPhone e do
iPad (AirPlay) e do Android (Miracast) e o mostra numa janela do Windows. Na
chamada, você compartilha essa janela como compartilharia qualquer outra.

Como usar:
1. Abra o Receptor de Tela Conexão Tech.
2. No iPhone ou iPad: Central de Controle > Espelhar Tela > Conexão Tech (nome
   do computador).
   No Android: Smart View ou Transmitir > Conexão Tech (nome do computador).
3. Digite no celular o código que aparece na janela. Se a janela perguntar,
   clique em Permitir.
4. Na chamada, compartilhe a janela "Celular — Conexão Tech".

O iPhone e o computador precisam estar na mesma rede; o Android só precisa
estar perto do computador. Celular Android sem Smart View ou Transmitir (Pixel,
por exemplo) não espelha. Receber Android depende da placa Wi-Fi do computador.
A tela vem sem áudio. O código vale só enquanto o app está aberto. Um celular
por vez.

Código aberto (GPLv3), baseado no UxPlay:
https://github.com/conexao-bit/receptor-iphone

iPhone, iPad e AirPlay são marcas da Apple Inc.; Android é marca do Google
LLC; Miracast é marca da Wi-Fi Alliance. Este app não é afiliado a elas.

**Recursos do produto** (um por linha)

- Espelhamento da tela do iPhone e do iPad numa janela do PC
- Espelhamento do Android com Smart View ou Transmitir (Miracast)
- Código de acesso mostrado na janela, ou aprovação com um clique
- Janela pronta para compartilhar em chamadas de vídeo
- Gira junto com o celular
- Sem conta e sem coleta de dados

**Palavras-chave:** espelhar tela, iPhone, iPad, Android, AirPlay, Miracast,
chamada, compartilhar tela

**Capturas:** `loja-1920x1080.png` do artefato `capturas` (workflow
`capturas`).

## Notas para a certificação (em inglês, para os revisores)

This is a Win32 desktop app (.NET WinForms) packaged as MSIX. It launches a
bundled open-source AirPlay receiver (uxplay.exe, GPLv3, source in the
repository above) to receive screen mirroring from an iPhone or iPad on the same
local network, and uses the Windows Miracast receiver API
(Windows.Media.Miracast) to receive an Android phone. It shows the phone screen
in the app window, so the user can share that window in a video call.

- runFullTrust: required because it is a desktop (Win32) app that starts the
  bundled receiver process.
- Firewall rules (desktop2:FirewallRules): inbound TCP/UDP for uxplay.exe (mDNS
  discovery and the AirPlay stream) and for ReceptorIphone.exe (Miracast RTSP
  and RTP stream).
- No account, no data collection, no audio.

**Justificativa do runFullTrust** (campo do envio, até 500 caracteres):

This is a Win32 desktop app (.NET WinForms) packaged as MSIX. It needs full
trust to start its bundled open-source AirPlay receiver (uxplay.exe, GPLv3)
and to receive Android screens through the Windows Miracast receiver API,
showing the phone screen in its own window so the user can share it in a
video call. No data is collected or sent anywhere.

How to test: put an iPhone or iPad on the same network as the PC, open the app,
then on the device go to Control Center > Screen Mirroring > "Conexão Tech
(<PC name>)" and enter the 4-digit code shown in the app window. The device
screen appears in the window. Android: on a phone with Smart View or Cast
(Samsung, for example), pick "Conexão Tech (<PC name>)" and enter the code
shown in the window (or click "Permitir" in the window if it asks). Android
needs a PC whose Wi-Fi supports Miracast; otherwise the window says it does not
receive Android. Without a phone, the app shows its waiting screen ("Esperando
o celular") with the instructions.
