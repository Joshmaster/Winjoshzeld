# Winjoshzeld 1.3.6.7 · Teste de instalação limpa

**Windows 11 x64 · Conta padrão · Zonai e Sheikah**

O objetivo é descobrir o que acontece no primeiro uso sem configurações de uma instalação anterior. Registre o resultado de cada linha com **OK**, **Falhou**, **Bloqueado** ou **Não testado**. Informe o identificador da linha ao relatar um problema.

| Ambiente da VM | Preencher |
| --- | --- |
| Versão e build do Windows (winver) | |
| Software da VM, memória e núcleos | |
| Resolução, escala, Hz e aceleração 3D | |
| Conta padrão, idioma e data | |
| Tema inicial, horário e observações | |

## 1. Preparar a máquina

1. Crie um snapshot da VM limpa. Use uma conta local padrão e uma pasta dentro do disco virtual. Desconecte pastas pessoais compartilhadas, sincronização de arquivos e unidades do computador anfitrião durante os testes de alteração.
2. Deixe o Windows sem Winjoshzeld, Windhawk ou RustyFiles instalados. Confira se o Iniciar, a barra, uma pasta, Win + E e a Lixeira abrem normalmente.
3. Copie para a mesma pasta o instalador, `Winjoshzeld-portatil.zip`, este roteiro, `Teste-VM-Winjoshzeld.ps1` e `Executar-Testes-VM.ps1`. Para testar o comportamento do download, faça o download diretamente na VM pela prévia do GitHub com a conta autorizada. Registre se usou cópia local ou download.
4. Confira o SHA-256. Se divergir, pare e registre a origem. A assinatura local é autoassinada por Josh. O Windows pode mostrar um aviso ou bloquear a abertura. Registre a tela e não instale certificados, desative o SmartScreen ou reduza as proteções. Se houver bloqueio, marque as etapas dependentes como bloqueadas.

**Arquivo** `Winjoshzeld-Setup.exe`

**SHA-256** `AB15753A1EE2A3DEE337263DEFE86EF9EB6AEB136AE676CAB49E143F54B7CCD1`

**SHA-256 do portátil** `FCCCE728316A92F68E0719BBC200B23FA6754E18BD4E14B971266FB6E88B5C9D`

```powershell
Get-FileHash -LiteralPath .\Winjoshzeld-Setup.exe -Algorithm SHA256
Get-AuthenticodeSignature -LiteralPath .\Winjoshzeld-Setup.exe | Format-List Status,StatusMessage
```

### Coleta opcional

Execute um comando por vez no PowerShell da VM, na pasta dos arquivos. O script lê o estado do Windows, grava hashes em JSON e cria arquivos descartáveis apenas quando solicitado. Não instala o app, não muda o Registro e não envia dados. Se a política da VM impedir o script, use o roteiro manual.

```powershell
.\Teste-VM-Winjoshzeld.ps1 -Etapa Antes
.\Teste-VM-Winjoshzeld.ps1 -Etapa Amostras
```

O segundo comando informa a pasta de teste. Guarde o JSON inicial. Para repetir em outra configuração, use um snapshot limpo e uma nova pasta. Em cada coleta, confira a data do arquivo.

## 2. Instalação e primeiro uso

| ID | Ação | Resultado esperado | Resultado |
| --- | --- | --- | --- |
| I01 | Abrir o instalador sem outro processo do app | Janela híbrida, versão 1.3.6.7 x64 e sem pedido de administrador | |
| I02 | Selecionar um tema, avançar e cancelar | Nenhuma associação, atalho ou aplicativo instalado | |
| I03 | Reabrir. Escolher Zonai e desligar visual do Windows, pastas e inicialização | Resumo reflete as escolhas. O aceite não vem marcado. Confiança no certificado permanece desmarcada | |
| I04 | Instalar e abrir | Sem dependências externas. Barra temática funcional. Atalho no Iniciar e entrada em Aplicativos instalados | |
| I05 | Abrir uma pasta da VM com a associação desligada | O gerenciador nativo continua disponível | |
| I06 | Encerrar pelo aplicativo e abrir de novo | Barra original volta ao sair. Tema e escolhas persistem | |
| I07 | Repetir a partir do snapshot em Sheikah com integração de pastas e início automático | Win + E e duplo clique abrem o Winjoshzeld. O início automático ocorre uma vez após novo login | |

Após instalar, execute `.\Teste-VM-Winjoshzeld.ps1 -Etapa Instalado`.

## 3. Arquivos e filtros

Repita a tabela em **cada tema**. Use apenas a pasta gerada por Amostras. Volte à raiz e limpe os filtros com Esc entre linhas. A pasta contém 9 arquivos e duas subpastas. Se o script estiver bloqueado, crie manualmente os nomes da tabela, anote os valores que diferirem e compare com a sua pasta.

| ID | Ação | Resultado esperado | Zonai | Sheikah |
| --- | --- | --- | --- | --- |
| F01 | Ordenar Nome duas vezes | Em ordem crescente, Pasta 2 precede Pasta 10 e arquivo 2 precede arquivo 10 | | |
| F02 | Usar a seta de cada coluna | Nome, Modificado em, Tipo e Tamanho abrem filtros. O texto do cabeçalho muda a ordem | | |
| F03 | Selecionar .txt e .csv em Tipo | 6 arquivos. Marcar outra coluna restringe o conjunto | | |
| F04 | Digitar `*.txt`, `?rquivo*`, `acao`, `arquivo OR ensaio` | 5, 3, 1 e 5 itens respectivamente | | |
| F05 | Digitar `tipo:txt`, `System.Size:>1kb`, `System.DateModified:>=2026-12-20` | 5, 1 e 1. Execute antes de alterar as amostras | | |
| F06 | Combinar `ext:.txt AND tamanho:>=2KB` e testar `data:20/12/2026..27/12/2026` | Apenas arquivo 10.txt em cada caso | | |
| F07 | Digitar `tamanho:>abc` e depois Esc | Erro legível, sem fechar a janela. Voltam 11 itens | | |
| F08 | Procurar `alvo-interno` e ativar Filtros → Incluir subpastas | Zero antes e um item depois. Confira o caminho e Abrir local do item | | |
| F09 | Durante busca maior, usar Esc e trocar de pasta | A pesquisa interrompe. A pasta seguinte não recebe resultados antigos | | |
| F10 | F5 com foco no filtro, lista e endereço | Atualiza a mesma pasta. Preserva foco, texto, posição e seleção | | |
| F11 | Ctrl + L, editar, selecionar parte do caminho e alternar por Alt + Tab | Ao retornar, a edição continua. Esc cancela. Enter valida. Clique no filtro muda o foco | | |
| F12 | Ordenar por data e reduzir para 810 × 450 com Detalhes | Indicador de ordem acessível e todas as colunas alcançáveis em Filtros | | |
| F13 | Ctrl + A e criar um arquivo em outra janela | O arquivo novo fica fora da seleção. Inserir acima da linha visível preserva essa linha | | |
| F14 | Criar pasta, renomear com F2, copiar, colar, recortar e mover | Conteúdo e pasta de destino corretos. Renomear resultado de subpasta mantém o diretório original | | |
| F15 | Arrastar um arquivo ao Bloco de Notas e depois a uma janela minimizada pela barra | Rastro do arquivo, ativação do destino e cancelamento por Esc | | |
| F16 | Usar Delete em uma cópia descartável e restaurar da Lixeira | Só a cópia selecionada é afetada. Para Shift + Delete, confira a confirmação e cancele | | |
| F17 | Testar Este Computador, unidades e Propriedades | Unidades da própria VM. Propriedades abre informações do sistema | | |
| F18 | Copiar, mover e excluir uma pasta descartável com milhares de itens enquanto navega, filtra e move a janela do Winjoshzeld | A operação continua no Windows e a interface permanece responsiva. Botões conflitantes ficam desativados até terminar; não há tela branca, perda de seleção indevida ou fechamento | | |
| F19 | Selecionar arquivo, pasta e múltiplos itens e usar Compactar em ZIP; repetir em RAR se o WinRAR estiver instalado | ZIP preserva nomes, subpastas e arquivos vazios sem congelar a janela. RAR só aparece com `Rar.exe` disponível e gera arquivo íntegro | | |
| F20 | Usar Abrir local do arquivo em um arquivo normal e em um atalho `.lnk` | A pasta correta abre na mesma janela, o destino real fica selecionado e filtros que o esconderiam são limpos | | |

O filtro implementa o conjunto acima de consultas. A busca recursiva não entra em junções e sinaliza resultados parciais em locais inacessíveis ou ao atingir o limite de 50 mil itens. O agrupamento de linhas e o ajuste manual de larguras não fazem parte desta versão.

### 3.1 Paridade do menu do Windows

O arquivo `Casos-Paridade-Windows.json` é a matriz obrigatória completa. Ele diferencia fundo do desktop, arquivo, pasta, atalho, seleção múltipla e conteúdo interno do Winjoshzeld. **Se o menu nativo aparecer quando o caso espera o menu temático, marque Falhou**, mesmo que o verbo do Windows funcione.

No mínimo, compare e execute estes verbos reais quando estiverem disponíveis na VM: Abrir, Abrir com, Enviar para o Meu Telefone, Compartilhar, Adicionar aos Favoritos/Acesso rápido, Compactar para, Copiar como caminho, Propriedades, Editar no Bloco de Notas, Copilot, WinRAR e Mostrar mais opções. Confira também Recortar, Copiar, Renomear, Compartilhar e Excluir. Extensões não instaladas devem ser marcadas **Não aplicável**, com o inventário anexado; não devem ser imitadas pelo app.

No desktop, faça clique direito com o mouse e também Shift+F10/tecla Menu. O pressionar deve manter a seleção normal do Explorer, mas o soltar deve abrir a janela temática do item. Teste clique em espaço vazio, ícone já selecionado, ícone diferente e múltiplos ícones. O menu não pode abrir sobre o item errado, cair silenciosamente no menu nativo ou perder submenus de extensões.

As referências oficiais usadas para formar a matriz são a documentação do [menu e das ações do Explorador](https://support.microsoft.com/en-au/windows/experience/fileexplorer/file-explorer-in-windows), dos [atalhos do Windows](https://support.microsoft.com/en-gb/accessibility/windows/keyboard-shortcuts-in-windows?nochrome=true), dos [formatos compactados](https://support.microsoft.com/en-gb/windows/experience/storage-filemanagement/zip-and-unzip-files?nochrome=true), do [Compartilhamento por proximidade](https://support.microsoft.com/en-us/windows/experience/connectivity-networking/share-things-with-nearby-devices-in-windows) e do [Vincular ao Celular](https://support.microsoft.com/en-gb/windows/apps/phonelink/seamlessly-transfer-content-between-your-devices).

## 4. Barra, temas e desempenho

| ID | Ação | Resultado esperado | Zonai | Sheikah |
| --- | --- | --- | --- | --- |
| B01 | Clicar duas vezes em sequência no Iniciar, pesquisa, rede/volume e calendário | Um clique abre e o próximo fecha. A barra antiga não pisca | | |
| B02 | Focar Iniciar, usar Enter e Espaço. Digitar e pressionar Esc duas vezes | Uma abertura por tecla. Primeiro Esc limpa. Segundo fecha e retorna ao botão | | |
| B03 | Ctrl + Alt + Espaço a partir do Bloco de Notas. Fechar e depois testar clique fora | Retorna à origem quando aplicável, sem roubar foco de uma janela escolhida | | |
| B04 | Fixar e desafixar um aplicativo. Passar o mouse pelas áreas da barra | Sem duplicação. Runa só em ícones de apps, nunca no relógio ou volume | | |
| B05 | Trocar de tema 5 vezes e navegar por pastas | Sem flashes brancos ou perda de edição. Menu e barra continuam interativos | | |
| B06 | Testar 30, 60 e 75 com o Iniciar aberto por 20 segundos. Digitar durante o movimento | Selo e runas continuam em movimento. Sem perda de teclas. Anote travamentos, CPU e memória | | |
| B07 | Desligar animações e minimizar as janelas | Sem movimento quando desligado. Observe a queda de atividade | | |
| B08 | Usar 100%, 125% e 150% de escala se disponíveis | Barra, menu, rodapé e botões dentro da área útil | | |
| B09 | Abrir a bandeja e usar Win + Shift + S | Captura acessível sem barra duplicada. Registre se a VM não oferecer o recurso | | |

Uma VM pode limitar a taxa de apresentação. Anote Hz e aceleração 3D. Na renderização por software, a moldura externa fica fixa e a animação se concentra no selo central, no campo de busca e nos ícones. O limite escolhido não garante a taxa física do monitor.

## 5. Atualização, saída e desinstalação

| ID | Ação | Resultado esperado | Resultado |
| --- | --- | --- | --- |
| R01 | Com o app aberto, tentar atualizar | O instalador solicita encerramento voluntário e preserva janelas | |
| R02 | Encerrar pelo app, executar o mesmo instalador e atualizar | Reinstalação sobre a mesma versão preserva tema e preferências. Registrar separadamente uma atualização de versão anterior, se disponível | |
| R03 | Conferir o início automático ligado e desligado em logins separados | Respeita a última escolha. Não deixa processos duplicados | |
| R04 | Encerrar pelo app e remover por Aplicativos instalados | Barra nativa, Win + E e pastas originais voltam. Entrada do aplicativo e atalho somem. Perfil salvo pode permanecer | |
| R05 | Reiniciar a VM e verificar Explorer, menu Iniciar e atalhos | Sem dependência do programa removido | |
| R06 | Reinstalar, ativar recuperação, confirmar `Winjoshzeld.exe` e `Winjoshzeld-Recovery.exe` e executar `Stop-Process -Name Winjoshzeld -Force` | O auxiliar tem nome independente, não é encerrado pelo comando e reabre uma única instância do app. A barra temática volta sem duplicação | |

Execute `.\Teste-VM-Winjoshzeld.ps1 -Etapa Atualizado` após R02 e `.\Teste-VM-Winjoshzeld.ps1 -Etapa Removido` após R05. Confira as diferenças registradas. Salve os JSONs e o roteiro preenchido fora da VM antes de restaurar o snapshot.

**Registro de falha** — ID, tema, build, escala, ação, esperado, observado, quantas vezes ocorreu e captura sem dados pessoais. Não envie chaves, tokens ou o perfil inteiro.

## 6. Instruções obrigatórias para o agente

O agente deve trabalhar **somente dentro da VM descartável**. Ele não deve executar o instalador no computador anfitrião, instalar o certificado, desativar SmartScreen/Defender, usar credenciais pessoais, conectar discos pessoais ou publicar uma nova versão. Antes de começar, deve confirmar por escrito:

- snapshot limpo criado;
- Windows 11 x64 e conta padrão;
- resolução, escala, frequência e aceleração 3D;
- ausência de Winjoshzeld, Windhawk e RustyFiles;
- barra, Iniciar, Win + E, Explorer, Lixeira e Win + Shift + S funcionando no estado inicial;
- SHA-256 do instalador igual ao valor deste roteiro.

O aviso do SmartScreen é um resultado do teste. Se não houver uma opção normal para continuar, o agente deve registrar **Bloqueado** e não contornar a proteção. O certificado autoassinado não deve ser colocado em Autoridades Raiz Confiáveis.

### Sequência que não pode ser alterada

1. Criar snapshot limpo e executar `Teste-VM-Winjoshzeld.ps1 -Etapa Antes`.
2. Executar `Teste-VM-Winjoshzeld.ps1 -Etapa Amostras` e guardar o caminho retornado.
3. Fazer I01–I07, primeiro com Zonai e depois restaurando o snapshot para Sheikah quando indicado.
4. Fazer F01–F20, B01–B09 e registrar CPU, memória, travamentos e flashes.
5. Baixar o código do branch `preview/1.3.6.7` e executar a auditoria automatizada da seção 7.
6. Fazer R01–R06, incluindo interrupção por nome, reinício real da VM e desinstalação.
7. Executar as coletas `Instalado`, `Atualizado` e `Removido` nos momentos indicados.
8. Copiar os resultados para fora da VM e só então restaurar o snapshot.

O agente não pode declarar aprovação se alguma etapa estiver sem resultado. Use **Não aplicável** apenas com uma justificativa objetiva, por exemplo ausência de segundo monitor virtual.

## 7. Auditoria automatizada completa

Baixe e extraia o código do branch abaixo em uma pasta da VM. Não é necessário instalar Git:

`https://github.com/Joshmaster/Winjoshzeld/archive/refs/heads/preview/1.3.6.7.zip`

Abra o Windows PowerShell x64 na raiz extraída. Substitua `C:\Kit` pela pasta que contém este roteiro e o instalador.

Antes da auditoria automatizada, encerre voluntariamente qualquer Winjoshzeld instalado e confirme no Gerenciador de Tarefas que `Winjoshzeld.exe` e `Winjoshzeld-Recovery.exe` saíram. O executor recusa iniciar sobre uma sessão pessoal ativa. Ele só encerra automaticamente binários de ensaio cujo caminho esteja dentro do diretório temporário do Windows.

```powershell
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$kit = 'C:\Kit'
$source = (Get-Location).Path
$results = Join-Path $kit ('resultados\Agente-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $results -Force | Out-Null

$qaScreen = ([Windows.Forms.Screen]::AllScreens |
    Sort-Object { $_.Bounds.Width * $_.Bounds.Height } | Select-Object -First 1).DeviceName
$private = .\qa\Run-PrivateDesktop.ps1 -Suite full -Screen $qaScreen `
    -Log (Join-Path $results '01-interface-privada-interna.log')
$private | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $results '01-interface-privada.json') -Encoding UTF8
if ($private.exitCode) { throw "Interface privada falhou: $($private.exitCode)" }
.\qa\DragDrop.ps1 *>&1 | Tee-Object (Join-Path $results '02-arrastar.log')
.\qa\Recovery.ps1 *>&1 | Tee-Object (Join-Path $results '03-recuperacao.log')
.\qa\Installer.ps1 *>&1 | Tee-Object (Join-Path $results '04-instalador-isolado.log')

$setup = Join-Path $kit 'Winjoshzeld-Setup.exe'
$hash = 'AB15753A1EE2A3DEE337263DEFE86EF9EB6AEB136AE676CAB49E143F54B7CCD1'
.\qa\FirstRow.ps1 -Exe $setup -ExpectedHash $hash *>&1 |
    Tee-Object (Join-Path $results '05-f5-primeira-linha.log')

.\qa\Perf.ps1 -RunName (Join-Path $results '06-desempenho') -Modes @(
    'Sheikah 30 6500','Zonai 30 6500',
    'Sheikah 60 6500','Zonai 60 6500',
    'Sheikah 75 6500','Zonai 75 6500'
)

.\Build.ps1 -Sandbox
$process = Start-Process .\bin\Winjoshzeld-Test.exe -WindowStyle Hidden -PassThru -Wait
if ($process.ExitCode) { throw "SetupAudit falhou: $($process.ExitCode)" }
Copy-Item .\bin\setup-test.log (Join-Path $results '07-setup-audit.log')

$verify = Join-Path $results 'pacote-verificacao'
Expand-Archive -LiteralPath (Join-Path $kit 'Winjoshzeld-portatil.zip') -DestinationPath $verify
Copy-Item -LiteralPath $setup -Destination $verify
try {
    .\qa\VerifyPackage.ps1 -Bin $verify -Output (Join-Path $results '08-trust.json')
    throw 'O certificado autoassinado foi aceito como confiança pública inesperadamente.'
} catch {
    if ($_ -notmatch 'Public distribution blocked') { throw }
    $_ | Out-String | Set-Content (Join-Path $results '08-bloqueio-esperado.txt') -Encoding UTF8
}
```

Também existe `Executar-Testes-VM.ps1` ao lado deste roteiro. Ele executa a mesma sequência automatizada, interrompe na primeira falha e cria `Resumo.json`. Os ensaios manuais de instalação real, reinício, SmartScreen, integração com o shell e desinstalação continuam obrigatórios.

```powershell
.\Executar-Testes-VM.ps1 -CodigoFonte 'C:\Teste\Winjoshzeld-preview-1.3.6.7'
```

### Cobertura esperada da suíte principal

`qa\Run-PrivateDesktop.ps1` cria um desktop Windows isolado e usa um mouse virtual baseado em `AutomationPeer/IInvokeProvider`; ele não move o ponteiro nem injeta teclas na sessão ativa. A execução deve terminar com `failures=0`. A referência desta versão em dois monitores é `checks=638 failures=0`, com quatro `SKIP` declarados: recuperação de foreground global e menu de ícone real do Explorer, uma vez por tema. Esses casos exigem o desktop interativo e permanecem no roteiro manual/isolado. Monitores, unidades e verbos nativos podem alterar de forma controlada a contagem. Sheikah e Zonai devem executar a mesma quantidade de verificações na mesma máquina.

| Grupo | Por tema | O que precisa passar |
| --- | ---: | --- |
| Filtros | 53 | Ordem natural, acentos, curingas, frases, AND/OR/NOT, campos AQS, tamanho, data, menus das quatro colunas, interseção/união, F5, Esc, pesquisa recursiva, cancelamento, limite e seleção sem filhos duplicados |
| Foco e leitura | 39–40 | Edição de endereço, watcher, troca de controle, cancelamento, F5 em filtro/lista/endereço, âncora visual, rolagem durante leitura, concorrência, descarte de pasta antiga e troca entre monitores quando disponível |
| Foco do Iniciar | 29 no desktop privado | Identidade de foco, mouse virtual para abrir/fechar Iniciar, busca, rede/volume e calendário, Return, Espaço, Esc e automação de acessibilidade; foreground global é testado separadamente |
| Painel | 33 | Limites 30/60/75, animação ligada/desligada, brilho do clique, troca de tema, última opção acessível e persistência de todas as chaves de barra, shell e arquivos |
| Iniciar | 22–24 | Enquadramento, categorias, busca, limpeza, fixar/desafixar, abrir aplicativo, energia com confirmação, configurações e Arquivos; ações dependentes do ambiente são registradas quando disponíveis |
| Controles rápidos | 16 | Calendário, rede, tela, Bluetooth, saída, volume, mudo, sincronização externa e fechamento |
| Arquivos | 63–66 | Comandos, ocultos, endereço, painel, cabeçalhos, criar, renomear, copiar, recortar, colar, ZIP assíncrono, abrir o destino real de atalhos, excluir, propriedades, histórico, mesma janela, janela explícita, reutilização externa, unidades disponíveis, locais e proteção de visualizações virtuais |
| Exclusão | 7 | Delete, Shift+Delete, confirmação, Lixeira, atalhos inválidos, nenhuma seleção e proteção durante edição/filtro |
| Atualização | 22 | Watcher, F5, foco, seleção, rolagem, arquivo novo fora de Ctrl+A, filtros preservados, Ctrl+F, Ctrl+L, navegação concorrente, Ctrl+H e janela mínima |
| Área de trabalho | 15–17 | Enquadramento, Exibir, Classificar, Atualizar, próxima imagem quando disponível, Novo, Configurações, Personalizar, Terminal, seleção de um ícone real, janela temática do item e verbos Abrir/Propriedades |
| Barra | 34 | Runa somente em apps, olho preservado, enquadramento, excedentes, menus, fixar/desafixar, atalhos fechados, reabertura, múltiplas janelas e ausência de resíduos |

As demais suítes devem apresentar:

| Suíte | Resultado obrigatório |
| --- | --- |
| `DragDrop.ps1` | 28 OK, 0 FAIL — Zonai e Sheikah, rastro, múltiplos itens, janela minimizada, barra e Esc |
| `Recovery.ps1` | 5 OK, 0 FAIL — retomada dos dois temas, saída limpa e limite de recuperação |
| `Installer.ps1` | 15 OK, 0 FAIL — consentimento, instalar Sheikah, atualizar para Zonai, arte incorporada e desinstalar |
| `FirstRow.ps1` | 4 OK, 0 FAIL — âncora da primeira linha e F5 em ambos os temas |
| `Perf.ps1` | seis execuções — Sheikah/Zonai em 30, 60 e 75; `draws` próximo ao limite, sem saída de erro |
| `Build.ps1 -Sandbox` | `setup-test.log` com 15 OK e nenhuma falha |
| `VerifyPackage.ps1` | bloqueio de distribuição pública esperado: `Pinned=True`, `PublicTrust=False` |

## 8. Testes reais que a suíte isolada não substitui

O agente deve executar e documentar estes cenários na instalação real da VM:

- primeiro início, segundo início e início após novo login;
- encerrar pelo painel, matar pelo Gerenciador de Tarefas e observar recuperação sem duplicar processos;
- barra nativa oculta durante o uso e restaurada ao encerrar/desinstalar;
- clique, clique duplo, botão direito, teclado, toque se disponível e arrastar para apps externos;
- fixar, desafixar, fechar, reabrir e trabalhar com duas janelas do mesmo aplicativo;
- abrir pastas pelo desktop, Iniciar, Win + E, atalhos `.lnk`, unidade, diálogo de outro programa e “Mostrar na pasta”;
- navegação na mesma janela sem aba adicional e sem flash branco;
- renomear, criar, copiar, mover, colar, Lixeira, restaurar, Delete e cancelar Shift + Delete;
- filtro por cabeçalho e texto, combinações, consulta inválida, pasta vazia, 300 itens, subpastas e cancelamento;
- unidades locais, removível/virtual se disponível, unidade desconectada e Propriedades do sistema;
- Iniciar, busca, controles rápidos, calendário, rede, volume, bandeja e Win + Shift + S;
- alternar Zonai/Sheikah, animação ligada/desligada, 30/60/75, escala e resolução;
- suspensão ou bloqueio da sessão quando a VM permitir, retorno e foco;
- reinstalar por cima, atualizar, desinstalar e reiniciar sem deixar associação quebrada.

## 9. Entrega obrigatória do agente

Na pasta `resultados`, o agente deve deixar:

- todos os `.log` e JSON gerados, sem editar resultados;
- `Relatorio-Agente-VM.md` com uma linha para cada ID I, F, B e R;
- `Resumo.json` com versão do Windows, VM, resolução, escala, Hz, tema, estado de cada etapa, contagens e caminhos das evidências;
- capturas ou vídeo apenas das falhas e transições visuais, sem informações pessoais;
- lista de processos e consumo em repouso, com Iniciar aberto e durante pesquisa recursiva;
- diferenças entre `Antes.json`, `Instalado`, `Atualizado` e `Removido`;
- conclusão explícita: **Aprovado**, **Reprovado** ou **Bloqueado**.

Só marque **Aprovado** quando não houver falha funcional, regressão crítica, associação quebrada, processo duplicado, barra nativa perdida, flash branco recorrente ou diferença inesperada após a remoção.
