# Mente Ativa VR — Professor Zé

Assistente cognitivo 3D para Meta Quest 2 (Unity 6 · URP · OpenXR · XR Interaction Toolkit 3.6).

---

## 1. Começar em 2 minutos

1. Abra o projeto no Unity 6.
2. Menu **Mente Ativa → 1. Criar cena demonstrativa do Professor Zé**.
   Cria (ou recria) `Assets/MenteAtivaVR/Scenes/ProfessorZe_Demo.unity` e põe-na em primeiro lugar no Build Settings.
3. Carregue em **Play**.
   - No Editor sem óculos: **botão direito do rato** para olhar à volta, **clique esquerdo** nos botões.
   - Atalhos: `P` pausa · `C` recentrar.
   - Com óculos ligados via Quest Link: os raios dos comandos funcionam nos painéis.

> Pode voltar a executar o menu 1 sempre que quiser repor a cena original. A cena é recriada do zero.

---

## 2. Estrutura do projeto

```
Assets/MenteAtivaVR/
├── Scripts/Runtime/            (assembly MenteAtiva.Runtime)
│   ├── Core/                   MenteAtivaTypes, MenteAtivaGame (fluxo), DesktopTestRig
│   ├── Data/                   PlayerProfile, LevelCatalog (30 níveis), QuestionBank (conteúdos pt-PT),
│   │                           AdaptiveDifficultyModel (lógica pura, testada)
│   ├── Managers/               PlayerProfileManager, PlayerProgressManager, CognitiveLevelManager,
│   │                           AdaptiveDifficultyManager, AccessibilityManager
│   ├── Assistant/              VirtualAssistantController, AssistantPersonality, AssistantConversationManager
│   │   ├── Voice/              AssistantVoiceController
│   │   ├── Rig/                AssistantArmRig (braço elástico para escrever/apontar)
│   │   └── Speech/             TTS Android, reconhecimento de voz Android, ditado Windows (Editor)
│   ├── Notebook/               VirtualNotebook, VirtualPencil
│   ├── Activities/             ActivityBase, QuestionActivity, MemoryCardGame, MemoryCard,
│   │                           MemoryGameDistractionSystem
│   └── UI/                     WorldUI (tema acessível), PlayerNameInput, ActivityHUD, GameScreens,
│                               ProfessionalDashboard
├── Scripts/Editor/             ProfessorZeBuilder (modelo + animações + Animator), MenteAtivaSceneBuilder
├── Tests/EditMode/             23 testes (níveis, progressão, dificuldade, conteúdos, nomes)
├── Animation/                  10 clips + ProfessorZe.controller (gerados)
├── Materials/  Prefabs/  Scenes/
```

---

## 3. Componentes e configuração no Inspector

Todos os campos são preenchidos automaticamente pelo menu 1. Esta tabela serve para montar outra cena à mão.

### Objeto `MenteAtiva_Sistemas`
| Componente | Campos importantes |
|---|---|
| **PlayerProfileManager** | `folderName`: subpasta em `persistentDataPath` (por omissão `MenteAtiva/perfis`). |
| **AccessibilityManager** | `defaults`: preferências antes de haver jogador (letra, contraste, voz, brincadeiras...). |
| **CognitiveLevelManager** | `unlockAllLevels`: só para testes. Desbloqueia os 30 níveis. |
| **AdaptiveDifficultyManager** | `baseIdleSeconds` (18 s): tempo parado antes do lembrete. `maxSupportForPranks` (1.3): acima disto as brincadeiras param. |
| **PlayerProgressManager** | `maxStoredResults`: limite do histórico por jogador. |
| **AssistantConversationManager** | `assistant` → Professor Zé. `maxIdleNudges`, `praiseChance`. |
| **MenteAtivaGame** | Ligações a todos os sistemas. `stageRoot` (palco), `uiHeightRoot` (painéis que se ajustam à altura dos olhos), `spotNotebook` / `spotBoard` (onde o Zé se coloca), `designEyeHeight` (1.2 m, sentado). |

### Objeto `ProfessorZe` (prefab `Prefabs/ProfessorZe.prefab`)
| Componente | Campos |
|---|---|
| **Animator** | Controller `Animation/ProfessorZe.controller`. Parâmetros: `State` (int) e `Walking` (bool). Update Mode: *Unscaled Time* (o Zé respira durante a pausa). |
| **VirtualAssistantController** | `animator`, `voice`, `personality`, `pencil`, `notebook`, `head`, `eyeLeft/Right`, `mouth`, `rightArm/leftArm`, `walkSpeed`, durações dos estados temporários. |
| **AssistantPersonality** | `assistantName`, `playfulness` e **todas as frases** (lista editável por categoria). Use `{nome}` para o nome do jogador. Menu de contexto: *Repor frases originais*. |
| **AssistantVoiceController** | `recordedLines` (frase → AudioClip), `resourcesFolder`, legendas (`subtitleHeight`, `subtitleForward`), `secondsPerWord`. |
| **AssistantArmRig** (em `OmbroD`/`OmbroE`) | `shoulder`, `armMesh`, `hand`, `restLength`, `maxStretch`. |
| **VirtualPencil** (em `.../Mao/Lapis`) | `tip` (ponta), `scratchAudio` (opcional), `wiggle`. |

### Objeto `CadernoVirtual`
**VirtualNotebook**: `pageWidth/Height`, materiais (capa, contracapa, tinta), `charactersPerSecond`, `drawSpeed`, `strokeWidth`, `inkColor`, `maxNotes`, `startOpen`. Se as referências de geometria estiverem vazias, o caderno constrói-se sozinho em `Awake`.

### Objetos `MenteAtiva_Interface` e `MenteAtiva_Atividades`
| Componente | Campo `anchor` / extra |
|---|---|
| PlayerNameInput | `panelAnchor`, `voice`, `commonNames` |
| GameScreens | `anchor` (menu, resultados, pausa, acessibilidade) |
| ActivityHUD | `anchor`, `professionalHoldSeconds` (3 s) |
| ProfessionalDashboard | `anchor`, `maxPinAttempts` |
| QuestionActivity | `panelAnchor`, `maxErrorsPerRound` |
| MemoryCardGame | `boardAnchor`, `distractions`, `cardSizePx`, `mismatchShowSeconds` |
| MemoryGameDistractionSystem | `maxPranksDivertido/Desafio`, `cooldownTurns`, probabilidades, `swapsBetweenRounds` |

---

## 4. O Professor Zé

**Máquina de estados**: Idle, Talking, Listening, Thinking, Writing, Helping, Celebrating, Confused, Playful (+ andar).
- Celebrating, Confused e Playful voltam sozinhos ao estado base.
- Enquanto fala, os estados passivos mostram a animação de falar. A boca segue a amplitude do áudio, ou uma animação procedural quando só há legendas.
- Olha para o jogador (cabeça), pestaneja e pisca o olho no estado Playful.
- Anda entre o caderno e o tabuleiro. Com «Menos animações» muda de sítio sem andar.
- **Escreve e aponta com o lápis**: o `AssistantArmRig` corre depois do Animator, roda o ombro para o alvo e estica o braço (estilo cartoon), para a ponta do lápis tocar exatamente no papel.

**Reações** (sempre gentis, nunca críticas): certo → celebra; errado → «Quase! Vamos tentar mais uma vez?». Depois de 2 erros (1 com apoio alto), oferece pista. Com o jogador parado: 1.º «Então, estamos a pensar numa estratégia?», depois «Queres uma pequena pista?» e o botão Ajuda pulsa.

**Substituir o modelo** por um personagem rigado (ex.: gerado ou de um artista):
1. Use um Animator Controller com os parâmetros `State` (int, valores de `AssistantState`) e `Walking` (bool).
2. Ligue `head`, `eyeLeft/Right`, `mouth` (ou deixe vazios) e um `AssistantArmRig` por braço, ou deixe vazios e o Zé aponta só com animação.
3. Ponha o `VirtualPencil` como filho da mão direita, alinhado com o braço.

---

## 5. Caderno e lápis 3D

O texto é escrito **no papel 3D** (TextMeshPro numa folha pautada), letra a letra, com o lápis a acompanhar cada letra.

API principal (`VirtualNotebook`, corrotinas):
```csharp
yield return notebook.Open();             // e Close()
yield return notebook.Write("LEMBRA-TE:\nCASA → CHAVE → FLOR");
yield return notebook.CircleWord("CHAVE");  // circunda uma palavra
yield return notebook.UnderlineLines();     // sublinha linha a linha
yield return notebook.DrawArrow(a, b);      // DrawLine, DrawPolyline, DrawEllipse
yield return notebook.DrawCheck(uv);        // DrawCross, DrawStar
yield return notebook.DrawClock(centro, raio, hora, minuto);
yield return notebook.Replace("novo texto");// apaga (animação) e escreve
yield return notebook.EraseAll();
notebook.SaveNote("Memória 1: concluído");  // página da esquerda «NOTAS»
Vector3 p = notebook.GetWordWorld("CHAVE", out bool found); // para apontar
```
Coordenadas de desenho: `uv` da página direita, de (0,0) em baixo à esquerda a (1,1) em cima à direita.

---

## 6. Os 30 níveis

| Área | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| **Memória** | 2 pares, 8 s | 3 pares, 10 s | 4 pares, 10 s | 5 pares, objetos variados | 6 pares | Sequência no caderno («Qual era o 2.º objeto?») |
| **Atenção** | contar letra entre 5 | 7 | 9 | 10, letras parecidas | 12, parecidas | 14 números parecidos |
| **Raciocínio** | +1 | +2 | +5/+10 | a descer | alternado (+1,+2) | dobro |
| **Linguagem** | letra que falta | intruso | sinónimos | opostos | provérbios | adivinha a palavra |
| **Dia a Dia** | objetos do dia a dia | horas certas (relógio desenhado) | meias horas e quartos | troco | lista de compras (memória) | dias da semana e rotinas |

- O número de opções sobe de 3 para 4, **nunca mais do que +1 por nível**.
- Os conteúdos são gerados localmente (`QuestionBank`), com nova variação em cada jogo, e funcionam sem internet.
- No jogo de pares o tempo por par diminui, mas nunca desce abaixo de 2 s por par.

---

## 7. Dificuldade adaptativa

Indicador interno por atividade (0–1, **não é diagnóstico**): 65% acerto + 20% autonomia (pistas) + 15% ritmo. O ritmo pesa pouco para não penalizar quem joga devagar.

| Situação | Efeito |
|---|---|
| Atividade ≥ 60% | Desbloqueia o nível seguinte (escolha livre no menu). |
| 2 atividades seguidas ≥ 75% | Recomenda o nível seguinte (**só +1**), menos apoio. |
| 1 atividade < 45% | Mesmo nível, **mais apoio**. |
| 2 atividades seguidas < 45% | Recomenda o nível anterior e mais apoio. Os níveis desbloqueados mantêm-se. |
| Repetir níveis antigos | Não altera o nível recomendado. |

**Apoio** (1.0 a 1.6): multiplica o tempo de observação, faz oferecer pistas mais cedo, mostra pistas automáticas (≥1.3), reduz uma opção (≥1.4) e suspende brincadeiras (>1.3).
Depois de 2 erros na mesma pergunta, o Zé mostra a resposta com calma e explica-a.

---

## 8. Brincadeiras no jogo da memória

| Modo | O que o Zé faz |
|---|---|
| **Tranquilo** | Nunca atrapalha. Só ajuda (aponta para o par e deixa espreitar). |
| **Divertido** (omissão) | Comentários engraçados, finge que se esqueceu e dança (distração visual opcional). Não aponta nem mexe em cartões. |
| **Desafio** | Pode apontar para um cartão errado (sempre com a legenda **[Brincadeira]** e revelado logo a seguir) e baralha 2 pares **entre rondas**, à vista do jogador, antes de uma nova fase de observação. |

Regras de justiça: nada durante a memorização; nunca troca cartões durante uma jogada; para depois de 2 erros seguidos ou com apoio alto; no máximo 3 brincadeiras (Divertido) ou 4 (Desafio) por nível, com intervalo mínimo entre elas.
O jogador pode desligar ou mudar o modo em *Acessibilidade → Brincadeiras do Zé*, e o profissional em *Painel → Definições*.

---

## 9. Voz

**Text-to-Speech (pt-PT)**, por ordem de prioridade, tudo offline:
1. **Frases gravadas**: em `AssistantVoiceController.recordedLines` (texto exato → AudioClip), ou ficheiros em `Assets/Resources/MenteAtiva/Voz/<chave>.wav`. A chave é o texto sem acentos, em minúsculas, com `_` (ver `AssistantVoiceController.ClipKey`). Ex.: «Olá! Como te chamas?» → `ola_como_te_chamas`. **É a forma recomendada de ter voz garantida no Quest.**
2. **TTS nativo do Android** (`android.speech.tts.TextToSpeech`, locale `pt-PT`). Funciona se o dispositivo tiver um motor TTS com voz portuguesa. **O Meta Quest pode não ter motor TTS instalado.** Nesse caso o jogo passa automaticamente à opção 3.
3. **Só legendas**, com a boca animada e uma duração calculada pelo número de palavras.

As legendas mostram sempre `[Brincadeira]` quando é uma brincadeira. A velocidade da fala é configurável (Devagar/Normal).

**Reconhecimento de voz** (opcional, desligado por omissão):
- Android: `android.speech.SpeechRecognizer` em pt-PT. Pede autorização de microfone. Depende de existir um serviço de reconhecimento no dispositivo, por isso **pode não estar disponível no Quest**.
- Editor/PC Windows: `DictationRecognizer` (usa o idioma do Windows).
- Só é usado para o nome. O texto reconhecido é sempre confirmado («Ouvi Maria. Está certo?»).
- **Nunca é gravado nem guardado áudio.** Há sempre alternativa: lista de nomes e teclado virtual com Ç e acentos.

Não há dependência de serviços na internet. Se quiser uma voz neural na cloud (ex.: Meta Voice SDK / Wit.ai), implemente `MenteAtiva.Speech.ISpeechSynthesizer` e mantenha as alternativas acima para quando não houver internet.

---

## 10. Perfis, progresso e painel profissional

- Ficheiros JSON em `Application.persistentDataPath/MenteAtiva/perfis/` (um por jogador e um `indice.json`).
- Guardam: nome, nível e apoio por área, níveis concluídos, resultados por atividade, preferências de acessibilidade, sessões e notas. **Sem áudio.**
- **Painel profissional**: manter premido o botão **«Prof.»** da barra de controlos durante 3 s. No primeiro acesso define-se um PIN de 4 dígitos, guardado como hash SHA-256 nas PlayerPrefs. Depois de 5 PIN errados, fica bloqueado 1 minuto.
  - Separadores: Resumo (por área, com evolução), Atividades, Sessões, Definições (brincadeiras, microfone, menos animações, repor níveis, apagar jogador mantendo o botão premido 3 s).
  - **Exportar CSV**: grava em `persistentDataPath/MenteAtiva/exportacoes/`.
  - O painel indica sempre que os dados **não constituem avaliação clínica nem diagnóstico**.

---

## 11. Acessibilidade

Letra Normal/Grande/Muito grande · Alto contraste (amarelo/azul-escuro) ou tema creme · Menos animações · Jogar sentado · Voz on/off · Velocidade da fala · Legendas · Microfone opcional · Botões grandes (≥ 11 cm) · Repetir instrução · Ajuda · Silenciar · **Pausa a qualquer momento** (e automática ao tirar os óculos) · Recentrar a vista.

O **palco** (Zé, secretária, atril) fica assente no chão. Os **painéis** sobem ou descem para a altura dos olhos ao recentrar, tanto sentado como de pé.

---

## 12. Compilar para Meta Quest 2

1. **Unity Hub → Installs → Unity 6 → Add modules → Android Build Support** (com OpenJDK e Android SDK & NDK Tools). *Neste momento este módulo não está instalado.*
2. Menu **Mente Ativa → 2. Configurar definições para Meta Quest 2**: IL2CPP, ARM64, API mínima 32, id `pt.menteativa.vr`, qualidade «Mobile» com `Mobile_RPAsset`. Oferece mudar a plataforma para Android.
3. **Project Settings → XR Plug-in Management → separador Android**: ativar **OpenXR** e o grupo **Meta Quest**.
   Em **OpenXR → Interaction Profiles** adicionar **Oculus Touch Controller Profile**. Resolver os avisos do *Project Validation*.
4. Ativar o modo de programador no Quest (app Meta Horizon), ligar por USB e aceitar a depuração.
5. **File → Build Profiles → Android → Run Device: Quest 2 → Build And Run**.

O jogo corre **sozinho no Quest** (não precisa de PC) e todo o conteúdo é local.

**Desempenho**: sem sombras em tempo real; ambiente marcado como *static* (batching); materiais URP com GPU instancing; o Zé tem cerca de 60 partes simples sem texturas; UI em poucos canvases. Para mais margem: juntar as malhas do Zé numa só (ou usar um modelo rigado *low-poly* com 1–2 materiais), ativar *Fixed Foveated Rendering* nas definições do Meta Quest e usar 72 Hz.

---

## 13. Testes

**Window → General → Test Runner → EditMode → Run All**: 23 testes (30 níveis, progressão gradual, regras adaptativas, geração válida de todas as perguntas, rótulos de horas em português, extração do nome a partir da fala e formatação das frases).

---

## 14. Limitações conhecidas

- Voz falada no Quest: depende de existir um motor TTS pt-PT ou de clips gravados. Sem eles, funcionam as legendas.
- O modelo do Zé é estilizado e feito de primitivas (leve e imediato). Um modelo artístico rigado melhora muito a apresentação comercial. Ver a secção 4.
- O reconhecimento de voz no Quest depende do sistema e não foi testado em dispositivo.
- Ainda não foi feita uma compilação Android, porque o módulo Android não está instalado nesta máquina.
