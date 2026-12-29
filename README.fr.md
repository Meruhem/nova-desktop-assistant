# Nova ♟️

[English](README.md) | **Français**

**Un petit pion d'échecs en 3D qui vit sur votre bureau Windows, vous écoute et vous répond en français, avec ou sans internet.**

![Nova : au repos, à l'écoute, en réflexion, en train de parler](docs/nova.png)

Nova flotte sur l'écran et se réveille quand vous dites son nom. Elle exécute tout de suite les commandes simples, interroge [Claude](https://claude.com/claude-code) quand vous avez internet, et passe à une petite IA installée sur votre PC quand vous ne l'avez pas.

Elle est conçue pour un portable ordinaire : 8 Go de mémoire et une carte graphique de 3 Go. Pas d'Electron, pas de moteur de navigateur, pas de clé API dans le code.

> **Langue :** Nova comprend et parle **seulement le français** pour l'instant. Les commentaires du code sont aussi en français.

## Ce qu'elle sait faire

- **Parler sans les mains.** Dites « Nova, … ». Elle attend quand vous hésitez ou laissez une phrase en suspens, vous laisse compléter pendant qu'elle réfléchit, et ignore les « euh » et les bégaiements.
- **Commandes immédiates, sans IA.** Ouvrir des logiciels, des dossiers et des sites, régler le volume ou la luminosité, rappels et minuteurs, notes, recherche de fichiers.
- **Avec internet : Claude.** Questions, recherche sur internet, fichiers et actions sur le PC, avec votre propre compte Claude Code.
- **Sans internet : une IA locale.** Qwen 3.5, en version 4B (plus juste) ou 2B (plus rapide). Nova choisit selon la question et la mémoire libre. Elle peut chercher, lister et lire vos fichiers, jamais les modifier.
- **Des yeux sur l'écran, seulement à la demande.** « Regarde mon écran », « clique sur Enregistrer ».
- **Une mémoire que vous pouvez corriger.** Ce qu'elle sait de vous est dans de simples fichiers texte, sur votre PC. « Oublie que… » l'efface.
- **Un bonjour du matin.** Un conseil d'échecs et un verset biblique par jour (désactivable).

## Ce qu'il faut

- Windows 11, 64 bits (seule version essayée)
- Un micro et une voix française
- Pour répondre avec internet : [Claude Code](https://claude.com/claude-code), installé et connecté à votre compte
- Pour répondre sans internet : environ 5 Go sur le disque, et de préférence une carte graphique compatible Vulkan

## Installation

**Le plus simple :** [téléchargez le projet](https://github.com/Meruhem/nova-desktop-assistant/archive/refs/heads/main.zip), décompressez-le, puis double-cliquez sur **`installer.cmd`**. Si Windows affiche un avertissement, c'est parce que le fichier n'est pas signé : cliquez sur *Informations complémentaires*, puis *Exécuter quand même*.

**Ou en une ligne :** ouvrez PowerShell et collez

```powershell
irm https://raw.githubusercontent.com/Meruhem/nova-desktop-assistant/main/installer.ps1 | iex
```

L'installateur demande quelle version vous voulez, puis fait tout : il fabrique le programme avec le compilateur C# de Windows, télécharge la voix et l'IA, compare chaque fichier à son empreinte officielle, pose une icône sur le bureau et lance Nova. Si la connexion coupe, relancez-le : il reprend où il s'était arrêté.

| Choix | Ce que vous avez | À télécharger |
|---|---|---|
| 1. Légère | La voix. Les réponses demandent internet et Claude Code | environ 0,3 Go |
| 2. Normale | La voix et une IA hors ligne rapide | environ 2,2 Go |
| 3. Complète | La voix et deux IA hors ligne, dont une plus précise | environ 4,9 Go |

S'il manque un composant gratuit de Microsoft (Visual C++), Windows demande votre accord pour l'ajouter. Tout va dans le dossier `Nova` de votre profil ; pour l'enlever, lancez `Desinstaller Nova.cmd` dans ce dossier.

Pour les réponses avec internet, installez aussi [Claude Code](https://claude.com/claude-code) et connectez-vous une fois.

<details>
<summary>Ce qui est téléchargé, et d'où</summary>

- [llama.cpp](https://github.com/ggml-org/llama.cpp/releases) b13791, Windows Vulkan
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp/releases) et ses [modèles](https://huggingface.co/ggerganov/whisper.cpp)
- [Qwen3.5 2B](https://huggingface.co/unsloth/Qwen3.5-2B-GGUF) et [Qwen3.5 4B](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF), Q4_K_M
- [Piper](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2) et sa [voix française](https://huggingface.co/rhasspy/piper-voices)

Les adresses exactes et les empreintes sont au début de `installer.ps1`. Pour fabriquer seulement le programme : `jarvis-pion\jarvis-pion\compiler.cmd`, qui crée `Jarvis.exe`, le premier nom du projet.

</details>

## Sécurité : à lire

Nova peut agir sur votre PC. Avec Claude, elle peut écrire des fichiers et lancer des commandes PowerShell.

- Dans cette version, **« Demander mon accord avant chaque action »** est activé au départ. Le réglage est dans le clic droit sur le pion. Si vous le coupez, la plupart des actions partent sans demander.
- Éteindre, mettre en veille et supprimer demandent toujours une confirmation avec les commandes de Nova.
- Elle refuse de lire les fichiers connus de mots de passe et de clés, et d'écrire dans une case de mot de passe ou une fenêtre de commandes. Ces règles réduisent le risque, sans le supprimer.
- Les serveurs de l'IA locale n'écoutent que sur `127.0.0.1`.
- Votre voix est transcrite sur votre PC. Avec internet, le texte de vos questions, les notes que Nova garde sur vous, les fichiers qu'elle lit pour répondre, et votre écran si vous lui demandez de le regarder, sont envoyés à Claude.

## À quoi s'attendre

Mesuré sur un portable i5-9300H, 8 Go de mémoire, GTX 1050 3 Go :

| | |
|---|---|
| Au repos | environ 50 Mo de mémoire, moins de 1 % du processeur |
| Première réponse sans internet | 30 à 40 secondes (le modèle 4B doit se charger) |
| Questions suivantes sans internet | environ 7 secondes |
| Essai sans internet, 10 questions | 4B : 10 justes, 2B : 7 justes |

Dix questions, c'est peu. Une IA locale peut inventer : vérifiez ce qui compte.

## Comment c'est fait

C# et WinForms, sans paquet NuGet. Le pion est une vraie forme en 3D, calculée une fois par le processeur au démarrage puis affichée comme de simples images : au repos, il ne coûte rien (`src/Rendu.cs`). Les fichiers `Tests*.cs` et le dossier `outils/` contiennent les essais, qui parlent au vrai programme avec une voix de synthèse.

## Remerciements

L'idée de départ vient de **J.A.R.V.I.S.**, l'assistant pour navigateur d'Aditya Dewaskar (licence MIT). Nova est un programme différent, écrit séparément en C#.

[Claude Code](https://claude.com/claude-code) (qui a aussi aidé à écrire Nova), [llama.cpp](https://github.com/ggml-org/llama.cpp), [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Qwen](https://huggingface.co/Qwen), [Piper](https://github.com/rhasspy/piper). Voix française : corpus SIWIS, [CC BY 4.0](https://datashare.is.ed.ac.uk/handle/10283/2353) ; `extras/pion.json` est une copie modifiée de son fichier de réglages. Versets : Louis Segond, 1910 (domaine public).

Nova est un projet personnel indépendant, sans lien avec Anthropic. Licence [MIT](LICENSE).
