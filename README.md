<p align="center">
  <img src="docs/capa.svg" width="100%" alt="Winjoshzeld · Zonai e Sheikah para Windows 11">
</p>

<p align="center">
  <strong>Uma barra, um menu Iniciar e um gerenciador de arquivos com dois temas animados.</strong><br>
  Windows 11 x64 &nbsp; · &nbsp; Português do Brasil &nbsp; · &nbsp; Instalação offline por usuário
</p>

<p align="center">
  <a href="https://github.com/Joshmaster/Winjoshzeld/releases/latest/download/Winjoshzeld-Setup.exe"><strong>Baixar instalador</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/Joshmaster/Winjoshzeld/releases/latest">Versões e checksums</a>
  &nbsp; · &nbsp; <a href="docs/Windows.md">Ajustes e recuperação</a>
</p>

## Escolha seu tema

![Instalador híbrido com Zonai à esquerda e Sheikah à direita](docs/Instalador.png)

Clique no olho ou no nome do tema para escolher. Os dois lados do instalador continuam animados. A marca de seleção identifica o tema que vai abrir no aplicativo.

| Zonai · Jade e ouro | Sheikah · Ciano e âmbar |
|:---:|:---:|
| ![Menu do botão direito em Zonai](docs/Menu-Zonai.png) | ![Menu do botão direito em Sheikah](docs/Menu-Sheikah.png) |

Troque o tema pelo painel do Winjoshzeld. A barra acompanha os monitores, o olho e as runas pulsam e os ícones se elevam ao passar o mouse. O Iniciar reúne pesquisa, categorias e aplicativos encontrados no próprio computador. O painel de controles rápidos dá acesso a volume e rede.

## Primeira instalação

1. Baixe **Winjoshzeld-Setup.exe** em [Releases](https://github.com/Joshmaster/Winjoshzeld/releases/latest). Se já estiver usando o app, escolha **Encerrar o app** no painel.
2. Abra o instalador com a conta que vai usar o Winjoshzeld. Selecione o tema e use **Ver todos os ajustes** para revisar as preferências do Windows.
3. Escolha se deseja associar pastas, usar o visual do Windows e iniciar ao entrar na conta. Clique em **Continuar**, confira o resumo e aceite os termos e os ajustes selecionados. Confiar no certificado é opcional. Escolha **Instalar** e depois **Abrir Winjoshzeld**.
4. Para atualizar, encerre o aplicativo e execute o instalador novo. O painel mantém as preferências de movimento, barra e navegação da instalação anterior.

O pacote contém o aplicativo e a arte dos dois temas. Usa WPF e o [.NET Framework 4.8 ou posterior do Windows](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server). Dispensa Windhawk, RustyFiles, WebView2, SDK e acesso à internet durante a instalação. Requer o shell do Windows e os componentes de sistema funcionando.

## Assinatura e segurança

Desde a versão 1.2.0, Josh assina o instalador e o aplicativo portátil com um certificado próprio para assinatura de código. Ele não possui validação de identidade por uma autoridade pública. O [SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) pode avisar ou impedir a execução antes de a janela aparecer. Se o Windows bloquear a abertura, mantenha as proteções ativas e consulte o administrador do computador.

Compare o SHA-256 do **arquivo** com o de `SHA256SUMS.txt` na mesma versão. Confira também a impressão digital SHA-256 do **certificado** do assinante. A impressão digital publicada por Josh é `CF912772EC5D83E802E76F27B7649BFFDB6A2D74A12EEBAE56EEC3EB19EDA205`.

```powershell
Get-FileHash .\Winjoshzeld-Setup.exe -Algorithm SHA256
$assinatura = Get-AuthenticodeSignature .\Winjoshzeld-Setup.exe
$assinatura | Format-List Status, StatusMessage
if (!$assinatura.SignerCertificate) { throw 'Assinatura ausente' }
$hash = [Security.Cryptography.SHA256]::Create()
[BitConverter]::ToString($hash.ComputeHash($assinatura.SignerCertificate.RawData)).Replace('-', '')
```

Uma cadeia sem raiz de confiança é esperada com um certificado próprio. Se o hash divergir, a assinatura estiver ausente ou o arquivo estiver alterado, interrompa a instalação.

<details>
<summary>O que acontece ao marcar a opção de confiança?</summary>

![Revisão do instalador e consentimento](docs/Aceite.png)

Em uma instalação nova, a opção vem desmarcada. A instalação funciona sem ela. Quando selecionada, adiciona apenas o certificado público ao repositório **Pessoas Confiáveis** da conta atual. Pode afetar outros arquivos assinados com a mesma chave em programas que consultam esse repositório. Não adiciona uma autoridade raiz e não garante reconhecimento público pelo Windows.

Para desfazer, desmarque a opção ao atualizar ou desinstale o aplicativo. O instalador remove somente o certificado adicionado por ele. A chave privada permanece na máquina de desenvolvimento. Compilações locais comuns saem sem assinatura.
</details>

## O que vem ativado

| Área | Padrão de uma instalação nova |
|---|---|
| Aparência | Zonai, olho e runas animados, ícones elevados. Limite de 75 FPS, ajustável para 60 ou 30. |
| Barra | Todos os monitores. A barra nativa fica oculta enquanto a barra temática está ativa. |
| Área de trabalho | Menu temático ao clicar com o botão direito em uma área vazia. |
| Arquivos | Abrir pastas na mesma janela e usar o Winjoshzeld para pastas e Win + E. |
| Windows | Modo escuro, transparência, barra centralizada, extensões e arquivos ocultos visíveis. [Lista completa](docs/Windows.md). |
| Login | Iniciar com o Windows fica desligado. Abra pelo menu Iniciar ou ative essa opção no painel. |

O limite de FPS não altera o monitor. A fluidez depende da tela, do hardware e das preferências de animação do Windows. O Explorer continua responsável pelo desktop e pelos componentes nativos.

## Atalhos

| Teclas | Ação |
|---|---|
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Espaço</kbd> | Abrir ou fechar o Iniciar temático com a barra ativa |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>E</kbd> | Abrir Arquivos com a barra ativa |
| <kbd>Win</kbd> + <kbd>E</kbd> | Abrir Arquivos com a integração ativa e o app em execução |
| <kbd>Shift</kbd> + botão direito | Usar o menu original na área de trabalho |
| <kbd>Ctrl</kbd> + <kbd>H</kbd> | Alternar itens ocultos em Arquivos |

## Voltar ao Windows

Use **Encerrar o app** para recuperar a barra do Windows. As associações de pastas e as preferências de aparência persistem. Para desfazer a instalação, abra **Configurações → Aplicativos → Aplicativos instalados → Winjoshzeld → Desinstalar**. O desinstalador preserva o perfil e restaura os valores anteriores de aparência que continuam com o valor aplicado. Veja [como recuperar a barra e as associações](docs/Windows.md).

## Compilar e testar

Use o Windows PowerShell de 64 bits na raiz do repositório.

```powershell
.\Build.ps1 -Setup                  # bin\Winjoshzeld-Setup.exe
.\Build.ps1                         # bin\Winjoshzeld.exe sem instalador
.\qa\Run.ps1                        # interface dos dois temas
.\qa\Installer.ps1                  # ciclo do instalador em perfil temporário
.\Build.ps1 -Sandbox
Start-Process .\bin\Winjoshzeld-Test.exe -Wait -WindowStyle Hidden
Get-Content .\bin\setup-test.log
```

**Estrutura** &nbsp; [Interface e integração](src) · [Recursos incorporados](Assets) · [Testes](qa)

Aplicativo independente de fã. Sem vínculo ou endosso da Nintendo ou da Microsoft.
