# Winjoshzeld 1.3.6.3 · Teste de instalação limpa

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
3. Copie para a mesma pasta o instalador, este roteiro e o script opcional `Teste-VM-Winjoshzeld.ps1`. Para testar o comportamento do download, faça o download diretamente na VM pela prévia do GitHub com a conta autorizada. Registre se usou cópia local ou download.
4. Confira o SHA-256. Se divergir, pare e registre a origem. A assinatura local é autoassinada por Josh. O Windows pode mostrar um aviso ou bloquear a abertura. Registre a tela e não instale certificados, desative o SmartScreen ou reduza as proteções. Se houver bloqueio, marque as etapas dependentes como bloqueadas.

**Arquivo** `Winjoshzeld-Setup.exe`

**SHA-256** `64DF46265F022F84C90B3E0A619E97F66F0813EDB839D413EEBDCE34005E4785`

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
| I01 | Abrir o instalador sem outro processo do app | Janela híbrida, versão 1.3.6.3 x64 e sem pedido de administrador | |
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

O filtro implementa o conjunto acima de consultas. A busca recursiva não entra em junções e sinaliza resultados parciais em locais inacessíveis ou ao atingir o limite de 50 mil itens. O agrupamento de linhas e o ajuste manual de larguras não fazem parte desta versão.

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

Execute `.\Teste-VM-Winjoshzeld.ps1 -Etapa Atualizado` após R02 e `.\Teste-VM-Winjoshzeld.ps1 -Etapa Removido` após R05. Confira as diferenças registradas. Salve os JSONs e o roteiro preenchido fora da VM antes de restaurar o snapshot.

**Registro de falha** — ID, tema, build, escala, ação, esperado, observado, quantas vezes ocorreu e captura sem dados pessoais. Não envie chaves, tokens ou o perfil inteiro.
