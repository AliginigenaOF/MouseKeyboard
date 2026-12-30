# Mouse&Keyboard

[English](README.md)

Gravador/reprodutor de macros de teclado e cliques do mouse para Windows que grava e reproduz **com a janela do jogo em foco**. Um único `.exe`, sem instalador e sem runtime extra (usa o .NET Framework que já vem no Windows 10/11).

## Download

Baixe o `MouseKeyboard-*.zip` mais recente em [Releases](../../releases/latest), extraia e execute o `MouseKeyboard.exe`.
Prefere compilar você mesmo? Veja [Compilar a partir do código](#compilar-a-partir-do-código).

## Atalhos (globais, funcionam dentro de jogos)

| Padrão | Ação |
|--------|------|
| **F7** | Iniciar / parar gravação |
| **F8** | Iniciar / parar reprodução |

Ambos são configuráveis. Clique no botão de tecla de **Gravar** ou de **Reproduzir** na janela e aperte a nova tecla ou um botão do mouse (3 = meio, 4 e 5 = botões laterais). `Esc` cancela. Clique esquerdo/direito e teclas modificadoras (Shift, Ctrl, Alt, Win) não podem ser usados.

Uma tecla definida como atalho é consumida pelo programa enquanto ele roda e **não chega ao jogo**, então prefira teclas que você não usa no jogo (teclas F, `Pause`, `Insert`, botões laterais do mouse). A escolha fica salva em `%AppData%\MouseKeyboard\hotkeys.txt`.

## Recursos

- Grava teclas apertadas/soltas (scan codes) e cliques do mouse (esquerdo/direito/meio, com a posição na tela), com tempo em milissegundos.
- A duração da gravação inclui o tempo parado até você apertar F7 para parar, então as repetições mantêm o ritmo original.
- Opções de reprodução: **repetições** (`0` = infinito), **pausa entre repetições** (ms) e **velocidade** (`1` = normal, `2` = dobro).
- Salvar/carregar macros em arquivos de texto `.macro`.
- Opção de janela *Sempre no topo*.
- Interface redimensionável e adaptada a DPI alto.
- 9 idiomas, em ordem alfabética pelo nome em inglês: Chinese, English, French, German, Italian, Korean, Portuguese, Russian, Spanish. O padrão é inglês e a última escolha fica salva em `%AppData%\MouseKeyboard\language.txt`.

## Limitações

- O **movimento** do mouse não é gravado, só os cliques. Eles são reproduzidos nas posições absolutas gravadas, no monitor principal.
- Jogos ou programas executados como Administrador ignoram entradas de programas sem elevação: nesse caso, execute o Mouse&Keyboard como Administrador.
- Jogos com anticheat podem bloquear ou sinalizar entradas simuladas.
- As traduções não foram revisadas por falantes nativos. Correções são bem-vindas via issues ou pull requests.

## Privacidade e segurança

- O programa **não tem nenhum código de rede**. Nada é enviado para lugar nenhum.
- As teclas só são capturadas entre o F7 (início) e o F7 (fim), ficam na memória e aparecem na lista de ações. Só vão para o disco se você clicar em **Salvar**.
- Os únicos outros arquivos gravados são as configurações de idioma e de atalhos citadas acima.

### Detecções de antivírus

O programa instala hooks globais de teclado e mouse (`SetWindowsHookEx`) e injeta entradas (`SendInput`). É assim que ele grava com o jogo em foco, e também é o comportamento que mecanismos heurísticos e de aprendizado de máquina associam a keyloggers, então alguns antivírus marcam builds sem assinatura como trojans genéricos (`Spy.Gen`, `Anomalous`, `ml.score`). É um falso positivo, mas você não precisa confiar na minha palavra: o código-fonte completo está neste repositório (`MouseKeyboard.cs`) e você pode gerar o `.exe` por conta própria.

Resultado do VirusTotal do binário da release: https://www.virustotal.com/gui/file/86e7b738e0de3020de1657a1c8fc941936c71e4acc4ad0af0c1acc6ff1478500

## Compilar a partir do código

Requisitos: Windows 10/11 (o compilador faz parte do .NET Framework 4.x embutido). Não precisa instalar nada.

1. Coloque `MouseKeyboard.cs`, `icon.ico` e `Compilar.bat` na mesma pasta.
2. Dê dois cliques em `Compilar.bat`.
3. O `MouseKeyboard.exe` é criado nessa pasta.

## Aviso

Use por sua conta e risco. Automatizar entradas pode violar as regras de jogos online e causar banimento. O autor não se responsabiliza por nenhuma consequência do uso deste software.

## Licença

[MIT](LICENSE) © 2026 AliginigenaOF
