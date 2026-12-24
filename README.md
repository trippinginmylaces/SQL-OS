# SQL OS

Deixa o Windows com cara de iOS: dock com zoom, barra em cima, Dynamic Island, Alt+Tab com prévias, temas, papel de parede animado e um app de Ajustes para configurar tudo.

É um programa que roda por cima do Windows. Não é um sistema operacional e não tem relação com bancos de dados SQL.

*An iOS-style dock, top bar, Dynamic Island, Alt+Tab, live wallpaper engine (Rust) and Settings app for Windows. The interface is in Brazilian Portuguese.*

![App de Ajustes](imagens/ajustes.jpg)

![Temas da dock](imagens/temas.png)

![Central de controle, notificações e desempenho](imagens/central.png)

![Apps em segundo plano](imagens/segundo.png)

## O que tem

- **Dock** no lugar da barra de tarefas, com zoom, ícones arredondados e aviso de app aberto.
- **Barra de cima** minimalista: hora, calendário e dois anéis com o uso de CPU e memória. Em notebook mostra a bateria.
- **Central de controle** como a do iPhone: internet, Bluetooth, modo avião, música, volume, brilho, não perturbe e atalhos.
- **Central de notificações** com cartões agrupados por app, para limpar um por um ou tudo de uma vez.
- **Apps em segundo plano**: a setinha da barra de cima mostra os apps escondidos perto do relógio e os minimizados. Clique para abrir, arraste para cima para fechar.
- **Dynamic Island** com música, notificações, volume e Caps Lock.
- **Letra da música** sincronizada na ilha.
- **Alt+Tab** com prévia das janelas, nas cores do tema.
- **Tela de apps** no lugar do menu Iniciar: a tecla Windows abre uma tela de ícones como a do iPhone, com páginas e busca.
- **Temas**: iOS, escuro, vidro, uma cor só, mangá e outros. Passar o mouse mostra a prévia, clicar aplica.
- **Papel de parede animado** com motor próprio, feito em Rust. Não precisa de outro programa.
- **Área de trabalho** no mesmo estilo: ícones dos atalhos, pastas, lixeira, ponteiro do mouse e cor de seleção, com várias opções de cada.
- **Cor do tema** automática, tirada do papel de parede ou da capa da música, ou escolhida por você.
- **App de Ajustes** com desenho da sua tela: passe o mouse para ver, clique para aplicar na hora.
- **Cuidar do PC**: limpar a memória, fechar processos, escolher o que abre sozinho, tirar apps que vieram com o Windows e apagar arquivos parados.

## Instalar

1. Baixe o `SQLOS-Setup.exe` na página de **Releases**.
2. Abra, escolha as opções e clique em **Instalar**. Não pede administrador.

O instalador não tem assinatura digital paga, então o Windows pode mostrar um aviso de "editor desconhecido". Se preferir não confiar no arquivo pronto, leia o código e [compile você mesmo](#compilar).

**Precisa de:** Windows 10 versão 1809 ou mais novo, 64 bits. Foi testado no Windows 10 22H2 com um monitor. No Windows 11, em notebook e com vários monitores ainda não foi testado; a bateria só foi conferida com valores simulados.

O app de Ajustes e os fundos do tipo página usam o WebView2, da Microsoft, que já vem no Windows 11 e na maioria dos Windows 10. Cenas e vídeos funcionam sem ele.

## Papel de parede animado

![Papel de parede](imagens/papel.jpg)

Na página **Papel de parede** dos Ajustes você escolhe:

| Tipo | O que é | Memória | Processador |
| --- | --- | --- | --- |
| **Cenas** | Seda, Aurora, Ondas, Chuva, Estrelas e Chamas, desenhadas na placa de vídeo | cerca de 50 MB | perto de 0% |
| **Vídeo** | Um arquivo seu. MP4 (H.264) funciona em qualquer PC | cerca de 90 MB | cerca de 0,2% |
| **Imagem** | Uma foto parada | nada | nada |
| **Página ou link** | HTML seu, um site ou um vídeo do YouTube (só o vídeo, no ponto da música, com letra se você quiser), além dos fundos Rosa 3D e Fogo | de 400 a 600 MB | depende da página |

Medido num PC só, em 1920x1440. As cenas e o vídeo usaram de 7% a 10% da placa de vídeo. No seu os números mudam.

- A cor da dock pode acompanhar o fundo sozinha, com quatro cores tiradas da imagem para você escolher, ou ficar na cor que você quiser.
- Dá para guardar um fundo para cada música. Quando ela toca, o fundo muda, e volta quando ela acaba.
- Pausa sozinho quando uma janela cobre a tela, na tela bloqueada e na bateria.
- Relógio no estilo do iPhone, em qualquer fundo animado: arraste para onde quiser. Tem vidro, ponteiros, tamanho, altura, letra, cores e segundos.
- Também dá para mudar velocidade, cor da cena, brilho, quadros por segundo e volume.
- Pode reagir à música. Ele mede só o volume do som, não grava nada.
- Por enquanto anima só o monitor principal.

## Área de trabalho

![Área de trabalho](imagens/mesa.png)

- **Ícones dos atalhos**, **pastas e lixeira**, **ponteiro do mouse** e **cor de seleção**, cada um com sua lista. O tamanho do ponteiro é uma barra, com prévia. Tudo vem desligado.
- **Do Windows** devolve o que você tinha antes, e desinstalar também.
- Atalhos criados para todos os usuários, as pastas fora da área de trabalho e a setinha dos atalhos precisam de administrador. Há um botão só para isso, e o Windows pergunta uma vez. As pastas e a setinha mudam quando o PC ligar de novo.
- O quadro claro em volta de um ícone selecionado é desenhado pelo Windows e continua igual.

## Cuidar do PC

![Memória e apps](imagens/memoria.jpg)

| Página | O que faz |
| --- | --- |
| **Memória e apps** | Mostra o uso, devolve a memória que os programas não estão usando e fecha processos. Pode limpar sozinho quando passa de 80% ou 90% |
| **Ao ligar o PC** | Liga e desliga os programas que abrem com o Windows, do mesmo jeito que o Gerenciador de Tarefas |
| **Limpeza** | Apaga temporários, relatórios de erro, cache de vídeo antigo e a Lixeira, só o que você marcar. Também remove apps que vieram com o Windows |
| **Ajustes extras** | 12 ajustes, um botão para cada: Bing na pesquisa, notícias, Edge escondido, aceleração do mouse, hibernação, telemetria e outros |

O que vale saber antes:

- **Limpar memória** ajuda quando ela está quase cheia. Com memória sobrando não muda nada, e limpar o cache pode deixar os programas mais lentos para abrir logo depois.
- **Fechar** um programa perde o que não foi salvo. Os processos do Windows, do antivírus e do próprio SQL OS não aparecem na lista.
- **Remover um app** apaga o que está guardado dentro dele. O app dá para devolver na mesma página, às vezes pela Microsoft Store.
- **Arquivos apagados** não voltam.
- Os ajustes extras que valem para o PC todo pedem permissão de administrador na hora. Cada um mostra o estado real do Windows, e **Desfazer tudo** devolve os valores de antes.

Ficou de fora de propósito: desligar o antivírus ou o Windows Update, tirar proteções do processador, remover a Loja ou o Edge, e ajustes de registro que prometem FPS e não mudam nada.

A lista dos ajustes extras está em [`turbo/extras.txt`](turbo/extras.txt).

## SQL OS Turbo (otimizador)

![SQL OS Turbo](imagens/turbo.png)

Ajusta o Windows em três níveis. Está na página **Desempenho** dos Ajustes e também existe como programa separado, sem instalação. Cada nível inclui o anterior.

| Nível | O que muda |
| --- | --- |
| **PC normal** | Tira anúncios e sugestões, desliga a gravação de jogos escondida, liga o Modo de Jogo |
| **PC fraco** | Fecha apps da Loja em segundo plano, tira transparência e animações, energia em alto desempenho (só sem bateria) |
| **PC ultra fraco** | Desliga sombras e efeitos de menus, menus sem espera, sem espiada da área de trabalho |

Há duas versões que fazem a mesma coisa. Escolha uma:

| Arquivo | Tamanho | Memória aberto |
| --- | --- | --- |
| `SQLOS-Turbo-Rust.exe` | 353 KB | cerca de 3 MB |
| `SQLOS-Turbo.exe` (C#) | 29 KB | cerca de 63 MB |

- **Desfazer tudo** devolve os valores que estavam antes. As duas versões leem o mesmo arquivo de volta.
- **Limpar temporários** apaga só arquivos parados há mais de 7 dias na pasta temporária do seu usuário. Isso não tem volta.
- Os três níveis não pedem administrador, não ficam rodando depois de fechados e não mexem no antivírus, no Windows Update nem em serviços.
- No nível 2 em diante, apps da Loja (como WhatsApp) podem deixar de avisar quando estão fechados.
- O ganho depende do PC. Não aumenta a força do processador ou da placa de vídeo. Em PC ultra fraco, o que costuma ajudar mais é tirar programas da inicialização, pela página **Ao ligar o PC** (no programa separado, pelo botão **O que abre com o Windows**), e deixar a dock desligada.

A lista completa está em [`turbo/ajustes.txt`](turbo/ajustes.txt).

## Preferências

Clique no **volume** da barra de cima e depois na **paleta**, ou abra **Ajustes do SQL OS** no menu Iniciar. O botão direito na dock também tem as opções mais usadas.

![Página da dock](imagens/dock.jpg)

| Quero | Onde |
| --- | --- |
| Trocar o visual inteiro | Temas |
| Trocar o fundo ou o consumo | Papel de parede |
| Mudar ícones, pastas e ponteiro do mouse | Área de trabalho |
| Mudar o relógio de lugar, estilo, letra e cor | Relógio |
| Mudar tamanho, zoom, cor e estilo dos ícones | Dock |
| Pôr, tirar e mudar a ordem dos apps | Apps da dock |
| Mostrar tudo na barra de cima, ou esconder o uso do PC | Barra de cima, em Informações |
| Letra da música | Dynamic Island |
| Usar o menu Iniciar original | Início, em Tela de apps. Ctrl+Esc também abre o original |
| Voltar para a barra do Windows | Geral |
| Abrir junto com o Windows | Geral |

Na primeira vez, a dock começa com os apps que já estavam fixados na sua barra de tarefas. Tudo fica em `%APPDATA%\SQLOS`.

## Privacidade

- Não tem conta, anúncio nem coleta de dados.
- Por padrão, a única conexão é com o [lrclib.net](https://lrclib.net), para buscar a letra: vão só o título e o artista da música. Navegadores ficam de fora por padrão, e dá para desligar em **Ajustes > Dynamic Island**. Se você usar um site como fundo, o site é aberto normalmente, como num navegador. Com um link do YouTube, o vídeo e a capa vêm do YouTube, a letra na tela vem desligada e, se você ligar em **Papel de parede > Ajustes**, vem do lrclib.net, inclusive para a música que toca no navegador, e o [SponsorBlock](https://sponsor.ajay.app) recebe só um pedaço embaralhado do código do vídeo, para pular aberturas sem música.
- O título da música que está tocando, e a capa, são lidos do próprio Windows para o fundo e a cor. Ficam só no seu PC.
- Notificações, nomes de janelas e a lista de apps em segundo plano são lidos só para mostrar na tela. Não são gravados.
- A tela de apps conta quantas vezes você abriu cada app, para sugerir os mais usados. Fica só no seu PC, em `%APPDATA%\SQLOS\iniciar.log`.
- Para saber se a tecla Windows veio sozinha, o programa olha as teclas enquanto está aberto. Nada do que você digita é gravado ou enviado.

## O que ele muda no Windows

Os botões de internet, Bluetooth e modo avião da central ligam e desligam o próprio Windows, e continuam assim depois de sair. A barra de brilho só aparece na tela de notebook. Monitor de mesa fica de fora porque alguns desligam e religam quando recebem esse comando.

Enquanto está aberto, o SQL OS esconde a barra de tarefas e os avisos que saltam na tela (eles passam a aparecer na ilha). Ao sair, tudo volta. O papel de parede só muda se você escolher um, e o anterior fica guardado. O mesmo vale para os ícones, as pastas, o ponteiro e a cor de seleção: eles continuam depois de sair e voltam quando você escolhe **Do Windows** ou desinstala.

Fechar um app no painel **Em segundo plano** encerra o programa de vez. Se ele abrir uma janela perguntando se quer salvar, o SQL OS deixa a resposta com você. No Windows 11 a setinha mostra a barra original, porque lá a lista não pode ser lida do mesmo jeito.

Os níveis do Turbo, os ajustes extras, os apps removidos e o que você desligou da inicialização **continuam valendo** depois de sair.

Se ele for encerrado à força e a barra do Windows não voltar, abra o SQL OS de novo e escolha **Geral > Sair do SQL OS** nos Ajustes.

## Desinstalar

Se você usou o Turbo ou os ajustes extras e quer o Windows como era, clique em **Desfazer tudo** nas duas páginas antes.

**Configurações > Aplicativos > SQL OS > Desinstalar.** A barra, os avisos, o papel de parede e a área de trabalho são devolvidos.

## Compilar

A dock e o instalador usam o compilador que já vem no Windows. O motor do papel de parede e o app de Ajustes precisam do [Rust](https://rustup.rs).

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

Para o Turbo, use `turbo\compilar.ps1`. A versão Rust precisa do [Rust](https://rustup.rs) instalado; sem ele, só a versão C# é feita.

Os arquivos saem na pasta `saida`.

## Créditos

- Forma da rosa: superfície paramétrica de Paul Nylander.
- Letras: [lrclib.net](https://lrclib.net).
- WebView2Loader.dll, da Microsoft, e pacotes Rust: veja [TERCEIROS.txt](TERCEIROS.txt).
- Feito com ajuda de IA (Claude). Projeto independente, sem ligação com Apple, Microsoft ou Anthropic.

Licença [MIT](LICENSE).
