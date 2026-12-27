# Integração com o Windows 11

[← Voltar ao projeto](../README.md)

O instalador atua apenas na conta que o executa. O nome do usuário, o caminho das pastas, a lista de aplicativos e os monitores vêm do computador de destino. O instalador cria um atalho em **Iniciar** e uma entrada em **Aplicativos instalados**.

| Local | Conteúdo |
|---|---|
| `%LOCALAPPDATA%\Programs\Winjoshzeld\Winjoshzeld.exe` | Aplicativo, temas e desinstalador |
| `%LOCALAPPDATA%\Winjoshzeld\App\perfil.ini` | Preferências do painel |
| `%LOCALAPPDATA%\Winjoshzeld\App\pastas.xml` | Comandos de abertura anteriores, quando associados |
| `%LOCALAPPDATA%\Winjoshzeld\App\windows.xml` | Valores de aparência anteriores, quando aplicados |

Mantenha o executável e os arquivos de recuperação no local original. A configuração **Aplicar o visual do Windows** é independente de **Abrir pastas e Win + E**. Para reverter só a aparência, execute novamente o instalador, desmarque essa opção e selecione **Atualizar**.

## Preferências de aparência

Valores em `HKEY_CURRENT_USER`. O caminho abreviado **CV** corresponde a `Software\Microsoft\Windows\CurrentVersion`. As entradas são DWORD, exceto `MinAnimate`, que é texto.

| Seção | Valores aplicados |
|---|---|
| CV\Themes\Personalize | `AppsUseLightTheme=0` · `SystemUsesLightTheme=0` · `EnableTransparency=1` |
| CV\Explorer\Advanced · barra | `TaskbarAl=1` · `TaskbarDa=0` · `ShowTaskViewButton=0` · `TaskbarAnimations=1` · `TaskbarGlomLevel=0` · `DisablePreviewDesktop=1` |
| CV\Explorer\Advanced · arquivos | `Hidden=1` · `HideFileExt=0` · `ShowSuperHidden=0` · `ShowStatusBar=1` · `IconsOnly=0` · `AutoCheckSelect=0` |
| CV\Search | `SearchboxTaskbarMode=1` |
| Software\Microsoft\Windows\DWM | `ColorPrevalence=0` · `EnableAeroPeek=1` |
| Control Panel\Desktop\WindowMetrics | `MinAnimate=1` |

As preferências ativam o modo escuro, transparência, animações, miniaturas, barra centralizada e agrupada, pesquisa por ícone e Aero Peek. Ocultam widgets, Visão de Tarefas e o atalho do canto para mostrar a área de trabalho. O Explorador mostra extensões, arquivos ocultos e barra de status, mantendo arquivos protegidos e caixas de seleção ocultos.

O Windows pode adiar a atualização até o próximo login. Políticas da organização e diferenças entre versões do Windows podem limitar alguns ajustes. A resolução, a frequência dos monitores, o papel de parede, as credenciais e as opções de segurança permanecem no computador de origem.

## Pastas e atalhos

A integração registra os comandos do usuário em `Software\Classes\Directory\shell` e no comando de abertura do Explorador. Na migração, também reconhece verbos genéricos de pasta anteriormente associados ao RustyFiles. O app trata Win + E enquanto está aberto e essa integração está habilitada. Algumas janelas especiais do Windows continuam usando o shell nativo.

Ao ativar o início automático, o painel cria a entrada `Winjoshzeld` em `CV\Run`. Ela usa o executável instalado com `--dock`. Em uma instalação nova, a opção fica desligada.

## Recuperação

Com a barra ativa, fechar a janela de Configurações ou de Arquivos mantém os atalhos disponíveis. Em **Barra e atalhos**, a opção **Recuperar a barra se o processo for interrompido** inicia um segundo processo do Winjoshzeld, visível no Gerenciador de Tarefas. A opção vem desmarcada em perfis novos e vale para a sessão atual. **Iniciar com o Windows** continua independente.

Se o processo principal parar, o auxiliar reabre a barra com o tema e os monitores configurados. Janelas abertas e operações de arquivos em andamento não são recuperadas. Encerrar os dois processos juntos impede a recuperação. Depois de três reinícios consecutivos sem um minuto de funcionamento estável, o auxiliar interrompe as tentativas e solicita a restauração da barra do Windows se ela estava oculta.

### Sair e restaurar o Windows

1. Para sair, escolha **Encerrar o app**. A barra original deve reaparecer.
2. Para devolver a abertura de pastas ao Windows, desmarque **Usar o Winjoshzeld para pastas e Win + E** no painel e aplique.
3. Se o aplicativo já estiver fechado e a barra continuar oculta, use o PowerShell para executar a recuperação. Ela também desativa a inicialização automática do app, sua barra e a integração de pastas.

```powershell
& "$env:LOCALAPPDATA\Programs\Winjoshzeld\Winjoshzeld.exe" --restore
```

4. Para remover, encerre o app e use **Aplicativos instalados**. O perfil fica salvo. O desinstalador usa uma cópia temporária em `%TEMP%`, que pode ser removida pela limpeza de arquivos temporários do Windows.

O modo sem instalador usa a mesma pasta de preferências da instalação normal. Evite alternar entre cópias com as associações ativadas. Antes de remover uma cópia sem instalador, desative suas integrações pelo painel.
