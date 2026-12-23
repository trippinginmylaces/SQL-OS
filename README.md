# SQL OS

Deixa o Windows com cara de iOS: dock com zoom, barra em cima, Dynamic Island, Alt+Tab com prévias, temas, papel de parede animado e um app de Ajustes para configurar tudo.

É um programa que roda por cima do Windows. Não é um sistema operacional e não tem relação com bancos de dados SQL.

*An iOS-style dock, top bar, Dynamic Island, Alt+Tab, live wallpaper engine (Rust) and Settings app for Windows. The interface is in Brazilian Portuguese.*

![App de Ajustes](imagens/ajustes.jpg)

![Temas da dock](imagens/temas.png)

## O que tem

- **Dock** no lugar da barra de tarefas, com zoom, ícones arredondados e aviso de app aberto.
- **Barra de cima** com hora, calendário, volume, internet, uso de CPU e memória, e botão de energia.
- **Dynamic Island** com música, notificações, volume e Caps Lock.
- **Letra da música** sincronizada na ilha.
- **Alt+Tab** com prévia das janelas, nas cores do tema.
- **Temas**: iOS, escuro, vidro, uma cor só, mangá e outros. Passar o mouse mostra a prévia, clicar aplica.
- **Papel de parede animado** com motor próprio, feito em Rust. Não precisa de outro programa.
- **App de Ajustes** com desenho da sua tela: passe o mouse para ver, clique para aplicar na hora.

## Instalar

1. Baixe o `SQLOS-Setup.exe` na página de **Releases**.
2. Abra, escolha as opções e clique em **Instalar**. Não pede administrador.

O instalador não tem assinatura digital paga, então o Windows pode mostrar um aviso de "editor desconhecido". Se preferir não confiar no arquivo pronto, leia o código e [compile você mesmo](#compilar).

**Precisa de:** Windows 10 versão 1809 ou mais novo, 64 bits. Foi testado no Windows 10 22H2 com um monitor. No Windows 11 e com vários monitores ainda não foi testado.

O app de Ajustes e os fundos do tipo página usam o WebView2, da Microsoft, que já vem no Windows 11 e na maioria dos Windows 10. Cenas e vídeos funcionam sem ele.

## Papel de parede animado

![Papel de parede](imagens/papel.jpg)

Na página **Papel de parede** dos Ajustes você escolhe:

| Tipo | O que é | Memória | Processador |
| --- | --- | --- | --- |
| **Cenas** | Seda, Aurora, Ondas, Chuva, Estrelas e Chamas, desenhadas na placa de vídeo | cerca de 50 MB | perto de 0% |
| **Vídeo** | Um arquivo seu. MP4 (H.264) funciona em qualquer PC | cerca de 90 MB | cerca de 0,2% |
| **Imagem** | Uma foto parada | nada | nada |
| **Página ou link** | HTML seu ou um site, além dos fundos Rosa 3D e Fogo | de 400 a 600 MB | depende da página |

Medido num PC só, em 1920x1440. As cenas e o vídeo usaram de 7% a 10% da placa de vídeo. No seu os números mudam.

- Pausa sozinho quando uma janela cobre a tela, na tela bloqueada e na bateria.
- Relógio com estilo, cor, tamanho e lugar. Também dá para mudar velocidade, cor da cena, brilho, quadros por segundo e volume.
- Pode reagir à música. Ele mede só o volume do som, não grava nada.
- Por enquanto anima só o monitor principal.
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
- Não pede administrador, não fica rodando depois de fechado e não mexe no antivírus, no Windows Update nem em serviços.
- No nível 2 em diante, apps da Loja (como WhatsApp) podem deixar de avisar quando estão fechados.
- O ganho depende do PC. Não aumenta a força do processador ou da placa de vídeo. Em PC ultra fraco, o que costuma ajudar mais é tirar programas da inicialização, pelo botão **O que abre com o Windows**, e deixar a dock desligada.

A lista completa está em [`turbo/ajustes.txt`](turbo/ajustes.txt).

## Preferências

Clique na **engrenagem** da barra de cima, ou abra **Ajustes do SQL OS** no menu Iniciar. O botão direito na dock também tem as opções mais usadas.

![Página da dock](imagens/dock.jpg)

| Quero | Onde |
| --- | --- |
| Trocar o visual inteiro | Temas |
| Trocar o fundo, o relógio ou o consumo | Papel de parede |
| Mudar tamanho, zoom, cor e estilo dos ícones | Dock |
| Pôr, tirar e mudar a ordem dos apps | Apps da dock |
| Letra da música | Dynamic Island |
| Voltar para a barra do Windows | Geral |
| Abrir junto com o Windows | Geral |
Na primeira vez, a dock começa com os apps que já estavam fixados na sua barra de tarefas. Tudo fica em `%APPDATA%\SQLOS`.

## Privacidade

- Não tem conta, anúncio nem coleta de dados.
- A única conexão é com o [lrclib.net](https://lrclib.net), para buscar a letra: vão só o título e o artista da música. Navegadores ficam de fora por padrão, e dá para desligar em **Ajustes > Dynamic Island**. Se você usar um site como fundo, o site é aberto normalmente, como num navegador.
- Notificações e nomes de janelas são lidos só para mostrar na tela. Não são gravados.

## O que ele muda no Windows

Enquanto está aberto, o SQL OS esconde a barra de tarefas e os avisos que saltam na tela (eles passam a aparecer na ilha). Ao sair, tudo volta. O papel de parede só muda se você escolher um, e o anterior fica guardado.

Se ele for encerrado à força e a barra do Windows não voltar, abra o SQL OS de novo e escolha **Geral > Sair do SQL OS** nos Ajustes.

## Desinstalar

**Configurações > Aplicativos > SQL OS > Desinstalar.** A barra, os avisos e o papel de parede são devolvidos.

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
