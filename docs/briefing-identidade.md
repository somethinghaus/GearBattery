# Briefing de identidade: app de bateria de periféricos para gamers

Peço **nomes**, **conceitos de logo** e **combinações de cor** para uma app pequena para Windows. Abaixo está tudo o que é preciso saber.

## 1. O produto numa frase

Um ícone na barra de tarefas do Windows que te diz quanta bateria têm o rato, o headset e o teclado sem fios, e que só chama a atenção quando algum está prestes a morrer.

## 2. O problema

- Cada marca de periféricos obriga a ter aberta a sua própria app: Logitech G HUB, MCHOSE HUB, Razer Synapse, etc.
- Essas apps são pesadas, correm em segundo plano e mostram notificações.
- Muitas vezes só se descobre que o rato ou o headset ficou sem bateria a meio de um jogo competitivo.

## 3. O que a app faz

- **Na barra (tray):** mostra **um só ícone**, o da app, monocromático como os ícones do sistema.
- **Ícone em estado normal:** neutro, branco na barra escura e preto na barra clara.
- **Ícone em estado de risco:** muda de cor quando **qualquer** periférico está em risco. Risco quer dizer abaixo de 15% ou, quando a app já aprendeu o consumo, menos de 1 hora de uso. O estado de risco deve mudar também a **forma** e não só a cor, por causa do daltonismo.
- **Ao clicar no ícone:** abre um popup por cima da barra, com uma linha por periférico ligado. Cada linha mostra:
  - o ícone do dispositivo (rato, headset, teclado) e o nome;
  - a percentagem;
  - o tempo restante ("~14 h restantes") ou, a carregar, o tempo até carregar ("cheio em 1 h 10");
  - "a aprender…" enquanto ainda não tem dados suficientes.
- **Periféricos desligados** não aparecem.
- **Sem nada ligado,** o popup mostra uma linha simples a dizer isso.
- **Botão direito:** "Arrancar com o Windows" e "Sair".
- **Sem notificações nem sons,** nunca.
- **Marcas suportadas:** funciona com várias marcas (Logitech, AULA, MCHOSE e outras a seguir). A app é **neutra**, não pertence a nenhuma.

## 4. Para quem

- Jogadores de PC competitivos: CS2 com FACEIT, Valorant e semelhantes. Jogam em ecrã inteiro e falam por voz (TeamSpeak, Discord).
- Olham para a app de relance, muitas vezes ao sair do jogo com alt-tab.
- Valorizam desempenho e detestam software que pesa ou que pode chatear o anti-cheat.

## 5. Valores e personalidade

| Valor | O que significa | Como se deve sentir |
|---|---|---|
| **Custo invisível** | ~0% de CPU, ~5 MB de RAM, seguro com VAC, FACEIT, Vanguard, EAC e BattlEye | Leve, discreto, de confiança |
| **Números honestos** | Só mostra tempos quando os aprendeu; diz "a aprender…" em vez de inventar | Preciso, técnico, sóbrio |
| **Silêncio até importar** | Neutro até haver risco; depois, um único sinal claro | Calmo, vigilante |
| **Neutra entre marcas** | Serve qualquer periférico | Sem cores nem formas de nenhuma marca de gaming |

Personalidade: um companheiro de equipa calado que só fala quando é preciso. Não é "gamer RGB", nem agressivo, nem uma mascote.

## 6. Pedido 1: nomes

- **Em inglês,** curto (1 palavra, de preferência até 7 letras) e fácil de dizer.
- Deve evocar a ideia de **vigiar, reserva, energia ou o último aviso**, sem ser literal ("BatteryMonitor" não).
- Não pode usar nem lembrar marcas existentes (Logitech, Razer, Corsair, SteelSeries, HyperX, MCHOSE, AULA).
- Verificar se há conflitos óbvios com apps conhecidas.
- **Entregar:** 10 a 15 nomes, cada um com uma linha sobre a ideia, mais os 3 favoritos com justificação.

## 7. Pedido 2: conceitos de logo

**Regras obrigatórias**
1. **O ícone de 16 px vem primeiro.** Tem de ler-se a 16×16 px na barra do Windows, desenhado sobre uma grelha de píxeis. As versões de 20, 24 e 32 px são desenhadas à parte.
2. **Monocromático por defeito.** A cor é um sinal (risco, a carregar), nunca decoração.
3. **Uma ideia numa frase e um gesto geométrico.** A construção tem de ser descrita por regras: grelha, raios, espessuras, ângulos.
4. **O estado de risco muda a forma,** por exemplo aparece um ponto ou um nível encolhe, além da cor.
5. **O sistema tem três peças:** o símbolo (tray), o ícone da app (instalador e menu Iniciar) e o wordmark. Cada uma funciona sozinha.
6. **O espaço negativo deve ter significado.**

**Referências de método:** Yusaku Kamekura (*Trademarks and Symbols of the World*), *kamon* japoneses, Takenobu Igarashi, Ikko Tanaka. Para a organização do sistema: Microsoft Fluent (ícones redesenhados por tamanho), SF Symbols da Apple, Nothing (cor só como sinal), Teenage Engineering (a informação é a marca).

**Proibido:**
- gradientes, brilho, néon, 3D, biseles;
- raio genérico, ou pilha com raio;
- circuitos e hexágonos;
- mascotes;
- monogramas "tech" sem ideia;
- verde Razer e azul Logitech;
- tudo o que pareça feito por IA.

**Entregar, para cada conceito (3 no mínimo):**
- o nome escolhido e a história do conceito (3 a 5 frases);
- a construção numa grelha de 64 unidades;
- o SVG do símbolo;
- o SVG de 16 px no estado normal e no estado de risco;
- o wordmark: fonte (Google Fonts), caixa, espaçamento, lockups, área de proteção e tamanho mínimo.

## 8. Pedido 3: combinações de cor

**Papéis de cor necessários**

| Papel | Uso |
|---|---|
| Fundo escuro | Popup no tema escuro do Windows |
| Fundo claro | Popup no tema claro |
| Texto e secundário | Leitura do nome, percentagens e tempos |
| Nível normal | Barras de bateria quando está tudo bem (neutro, sem cor) |
| **Risco** | A única cor que acende o ícone da tray |
| **A carregar** | Só enquanto entra corrente |

**Requisitos**
- Ligadas a **energia**, como luzes de tablier, filamento, corrente ou brasa, mas sóbrias.
- Precisam de funcionar nos temas claro e escuro do Windows 11: indicar o tom para cada fundo.
- Contraste de texto de pelo menos 4,5:1. Risco e "a carregar" distinguem-se também pela luminosidade, não só pelo tom.
- Cores sempre planas.

**Entregar:** 4 a 6 paletas com hex, papéis, contrastes e uma frase sobre a ideia de cada uma.

## 9. Já explorado (não repetir, mas podes melhorar)

- **Telltale:** um manómetro de combustível desenhado com uma só linha que vira ponteiro, parado no limiar de 15%. Em reserva, acende-se uma luz no E. Âmbar para o risco.
- **Vigil:** um brasão de quatro quartos (os periféricos) com uma cruz de mira no meio. Em risco, aparece um ponto ao centro. Vermelhão para o risco.
- **Ebb:** um E desenhado como uma pilha em corte, em que a barra do meio é a carga. Quando a bateria está fraca, a barra encolhe e o E passa a ler-se como L de "low". Brasa e verde-corrente.

## 10. Contexto técnico (limita o design)

- App nativa para Windows 11, num único .exe de cerca de 5 MB de RAM.
- O ícone da tray é desenhado em código (GDI), com 16 a 32 px conforme a escala do ecrã.
- O popup segue as formas do Windows 11: cantos de 8 px, controlos de 4 px, letra Segoe UI Variable e algarismos tabulares.
- Interface em português (pt-PT); a marca em inglês.
