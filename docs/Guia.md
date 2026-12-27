# Instalação e segurança

[Voltar ao projeto](../README.md)

## Primeira instalação

1. Baixe **Winjoshzeld-Setup.exe** em [Releases](https://github.com/Joshmaster/Winjoshzeld/releases/latest). Se já estiver usando o app, escolha **Encerrar o app** no painel.
2. Abra o instalador com a conta que vai usar o Winjoshzeld. Selecione o tema e use **Ver todos os ajustes** para revisar as preferências do Windows.
3. Escolha se deseja associar pastas, usar o visual do Windows e iniciar ao entrar na conta. Clique em **Continuar**, confira o resumo e aceite os termos e os ajustes selecionados. Confiar no certificado é opcional. Escolha **Instalar** e depois **Abrir Winjoshzeld**.
4. Para atualizar, encerre o aplicativo e execute o instalador novo. O painel mantém as preferências de movimento, barra e navegação da instalação anterior.

O pacote contém o aplicativo e a arte dos dois temas. Usa WPF e o [.NET Framework 4.8 ou posterior do Windows](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server). A instalação funciona offline. Requer o shell do Windows e os componentes de sistema funcionando.

## Assinatura e segurança

A partir da versão 1.2.0, o instalador e o aplicativo portátil usam um certificado de assinatura de código autoassinado. Ele não possui validação de identidade por uma autoridade pública. O [SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) pode avisar ou impedir a execução antes de a janela aparecer. Se o Windows bloquear a abertura, mantenha as proteções ativas e consulte o administrador do computador.

Compare o SHA-256 do **arquivo** com o de `SHA256SUMS.txt` na mesma versão. Confira também a impressão digital SHA-256 do **certificado** do assinante. A impressão digital do certificado é `CF912772EC5D83E802E76F27B7649BFFDB6A2D74A12EEBAE56EEC3EB19EDA205`.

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

![Revisão do instalador e consentimento](Aceite.png)

Em uma instalação nova, a opção vem desmarcada. A instalação funciona sem ela. Quando selecionada, adiciona apenas o certificado público ao repositório **Pessoas Confiáveis** da conta atual. Pode afetar outros arquivos assinados com a mesma chave em programas que consultam esse repositório. Não adiciona uma autoridade raiz e não garante reconhecimento público pelo Windows.

Para desfazer, desmarque a opção ao atualizar ou desinstale o aplicativo. O instalador remove somente o certificado adicionado por ele.
</details>

## O que vem ativado

| Área | Padrão de uma instalação nova |
|---|---|
| Aparência | Zonai, olho e runas animados, ícones elevados. Limite de 75 FPS, ajustável para 60 ou 30. |
| Barra | Todos os monitores. A barra nativa fica oculta enquanto a barra temática está ativa. |
| Área de trabalho | Menu temático ao clicar com o botão direito em uma área vazia. |
| Arquivos | Abrir pastas na mesma janela e usar o Winjoshzeld para pastas e Win + E. |
| Windows | Modo escuro, transparência, barra centralizada, extensões e arquivos ocultos visíveis. [Lista completa](Windows.md). |
| Login | Iniciar com o Windows fica desligado. Abra pelo menu Iniciar ou ative essa opção no painel. |

O limite de FPS não altera o monitor. A fluidez depende da tela, do hardware e das preferências de animação do Windows. O Explorer continua responsável pelo desktop e pelos componentes nativos.

Em máquinas onde o WPF usa renderização por software, o Winjoshzeld mantém a moldura externa da arte estável e anima o selo central, as runas e os ícones. Isso reduz a área recomposta sem remover a identidade dos temas. Os limites de 30, 60 e 75 controlam o ritmo solicitado pelo aplicativo. A taxa apresentada também depende da VM, do monitor e do compositor do Windows.

Em **Arquivos**, as setas dos cabeçalhos combinam filtros de nome, data, tipo e tamanho. A caixa de pesquisa reconhece curingas, `OR`, `AND`, `NOT`, `tipo:`, `tamanho:` e `data:`. A pesquisa em subpastas é opcional, cancelável e não percorre junções. Locais inacessíveis e o limite de 50 mil itens são indicados como resultado parcial.

## Voltar ao Windows

Use **Encerrar o app** para recuperar a barra do Windows. As associações de pastas e as preferências de aparência persistem. Para desfazer a instalação, abra **Configurações → Aplicativos → Aplicativos instalados → Winjoshzeld → Desinstalar**. O desinstalador preserva o perfil e restaura os valores anteriores de aparência que continuam com o valor aplicado. Veja [como recuperar a barra e as associações](Windows.md).
