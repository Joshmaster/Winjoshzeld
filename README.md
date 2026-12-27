<p align="center">
  <img src="docs/Winjoshzeld.gif" width="100%" alt="Winjoshzeld para Windows 11 · Os olhos animados de Zonai e Sheikah">
</p>

<p align="center">
  <a href="https://github.com/Joshmaster/Winjoshzeld/releases/latest/download/Winjoshzeld-Setup.exe"><img width="224" src="docs/instalar.svg" alt="Baixar instalador"></a>
  &nbsp;
  <a href="https://github.com/Joshmaster/Winjoshzeld/releases/latest/download/Winjoshzeld-portatil.zip"><img width="224" src="docs/portatil.svg" alt="Versão portátil"></a>
</p>

<p align="center">
  <strong>Dois temas animados para o Windows 11</strong><br>
  Português do Brasil &nbsp; · &nbsp; x64 &nbsp; · &nbsp; Instalação offline
</p>

## Jade e ouro ou ciano e âmbar?

No **Zonai**, um olho verde pulsa entre círculos de runas douradas. No **Sheikah**, o azul ilumina os circuitos ao redor da íris. Escolha um tema ao instalar e troque quando quiser pelo painel do Winjoshzeld.

<p align="center">
  <img src="docs/Menu-Zonai.png" width="43%" alt="Menu da área de trabalho com o tema Zonai">
  &nbsp;&nbsp;
  <img src="docs/Menu-Sheikah.png" width="43%" alt="Menu da área de trabalho com o tema Sheikah">
</p>

### Na área de trabalho

- **Barra de tarefas** · Clique com o botão direito em um aplicativo e selecione **Fixar na barra de tarefas**. O atalho permanece na barra do Winjoshzeld mesmo depois de fechar a janela.
- **Segundo plano** · Feche Arquivos e Configurações para manter apenas a barra ativa. Em **Barra e atalhos**, ative **Recuperar a barra se o processo for interrompido** para reabri-la automaticamente na sessão atual. Um auxiliar independente e invisível cuida da retomada; use **Encerrar o app** para sair sem recuperação.
- **Iniciar** · Encontre um aplicativo pela busca, navegue por categoria ou fixe seus favoritos.
- **Arquivos** · Em **Este Computador**, acesse as unidades ou clique em **Propriedades do sistema** para consultar as especificações do PC. As setas dos cabeçalhos filtram nome, data, tipo e tamanho. A caixa aceita curingas e combinações como `*.txt OR *.pdf`, `tipo:png`, `tamanho:>1MB` e `data:hoje`. **Filtros → Incluir subpastas** faz uma pesquisa cancelável no conteúdo abaixo da pasta atual. Cópias, movimentações, exclusões e compactações ZIP são executadas sem congelar a janela. Quando o WinRAR está instalado, o menu também cria RAR. **Abrir local do arquivo** resolve atalhos `.lnk` e seleciona o destino real.
- **Arrastar e soltar** · O ícone e o nome acompanham o ponteiro. Ao arrastar vários itens, o número indica o total selecionado. Segure sobre o ícone da barra até a janela aparecer e solte os arquivos dentro dela. Para abrir em um app compatível com **Abrir com**, solte diretamente no ícone. Use **Esc** para cancelar.
- **Controles rápidos** · Ajuste o volume e acesse as opções de rede direto da barra.

### Primeiros passos

1. [Baixe o instalador](https://github.com/Joshmaster/Winjoshzeld/releases/latest/download/Winjoshzeld-Setup.exe) e escolha o tema pelo olho ou pelo nome.
2. Revise as opções de aparência do Windows, abertura de pastas e início automático.
3. Selecione **Continuar**, confirme as preferências e clique em **Instalar**.

<p align="center"><img src="docs/Instalador.png" width="90%" alt="Seleção dos dois temas e opções de instalação"></p>

Para experimentar sem instalar, extraia a [versão portátil](https://github.com/Joshmaster/Winjoshzeld/releases/latest/download/Winjoshzeld-portatil.zip) em uma pasta e abra **Winjoshzeld.exe**. As duas versões usam o mesmo perfil.

[Guia de instalação e segurança](docs/Guia.md) &nbsp; · &nbsp; [Ajustes do Windows](docs/Windows.md) &nbsp; · &nbsp; [Todas as versões](https://github.com/Joshmaster/Winjoshzeld/releases)

Para validar uma instalação nova sem alterar o computador principal, use o [roteiro de homologação em VM](docs/Homologacao-VM.md).

## Atalhos

| Teclas | Ação |
|---|---|
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Espaço</kbd> | Abrir ou fechar o Iniciar temático com a barra ativa |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>E</kbd> | Abrir Arquivos com a barra ativa |
| <kbd>Win</kbd> + <kbd>E</kbd> | Abrir Arquivos com a integração ativa e o app em execução |
| <kbd>Shift</kbd> + botão direito | Usar o menu original na área de trabalho |
| <kbd>Ctrl</kbd> + <kbd>H</kbd> | Alternar itens ocultos em Arquivos |
| <kbd>Ctrl</kbd> + <kbd>F</kbd> | Focar o filtro de Arquivos. <kbd>Esc</kbd> limpa texto, colunas e busca em subpastas |
| <kbd>F5</kbd> | Atualizar a pasta preservando filtro, foco, seleção e posição |
| <kbd>Delete</kbd> | Mover a seleção para a Lixeira. O Windows avisa se não puder usar a Lixeira. |
| <kbd>Shift</kbd> + <kbd>Delete</kbd> | Excluir a seleção permanentemente após confirmação |
| <kbd>Alt</kbd> + <kbd>Enter</kbd> | Ver as propriedades do item em foco ou do sistema em **Este Computador** sem seleção |

<details>
<summary>Compilar e testar</summary>

Use o Windows PowerShell de 64 bits na raiz do repositório.

```powershell
.\Build.ps1 -Setup                  # bin\Winjoshzeld-Setup.exe
.\Build.ps1                         # bin\Winjoshzeld.exe sem instalador
.\qa\Run.ps1                        # interface dos dois temas
.\qa\Recovery.ps1                   # recuperação e saída em uma cópia isolada
.\qa\Installer.ps1                  # ciclo do instalador em perfil temporário
.\Build.ps1 -Sandbox
Start-Process .\bin\Winjoshzeld-Test.exe -Wait -WindowStyle Hidden
Get-Content .\bin\setup-test.log
```

**Estrutura** &nbsp; [Interface e integração](src) · [Recursos incorporados](Assets) · [Testes](qa)

</details>

Aplicativo independente de fã. Sem vínculo ou endosso da Nintendo ou da Microsoft.
