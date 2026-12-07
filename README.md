<p align="center"><img src="docs/icone.png" width="96" alt="Icône de Nopp"></p>

# Nopp

**Change le mode de bruit de tes Galaxy Buds2 Pro depuis ton PC Windows**, sans sortir ton téléphone : réduction de bruit, son ambiant ou désactivé, d'un raccourci clavier ou d'un clic.

*Nopp* veut dire « oreille » en wolof.

![Le panneau de Nopp](docs/apercu.png)

## Ce que fait Nopp

- **Ctrl + Alt + N** passe au mode suivant : réduction de bruit, son ambiant, désactivé. Une bulle discrète en bas de l'écran confirme le nouveau mode.
- **Un panneau près de l'horloge** (clic sur l'icône) : les trois modes, la batterie de chaque écouteur et du boîtier, le volume du son ambiant en 5 crans (Très bas, Bas, Normal, Fort, Max).
- **L'icône change avec le mode**, et Nopp suit aussi les changements faits en touchant les écouteurs.
- **Réglages** : raccourci modifiable, un raccourci direct par mode, choix des modes du cycle, bulle à l'écran, clic sur l'icône = mode suivant, démarrage avec Windows.
- Se connecte tout seul dès que les Buds sont reliés au PC, et se reconnecte après une coupure.
- Un seul fichier d'environ 130 Ko, rien à installer, aucune connexion Internet.

<p align="center"><img src="docs/bulle.png" alt="La bulle à l'écran"></p>

## Installation

1. Télécharge **Nopp.zip** dans la [dernière version](https://github.com/fpapef/nopp/releases/latest).
2. Fais un clic droit sur le fichier, puis *Extraire tout*. Mets **Nopp.exe** dans un dossier où il restera, par exemple `Documents\Nopp`.
3. Double-clique sur **Nopp.exe**. Si Windows affiche « Windows a protégé votre ordinateur », clique sur *Informations complémentaires*, puis *Exécuter quand même*.
4. Connecte tes Buds au PC en Bluetooth, comme pour écouter de la musique : Nopp les trouve tout seul.

Il faut Windows 10 ou 11. Le .NET Framework 4 dont Nopp a besoin est déjà présent sur Windows.

## Si ça ne marche pas

| Ce que tu vois | Ce qu'il faut faire |
|---|---|
| « En attente des écouteurs » alors que Windows les dit connectés | Windows les relie en audio LE. Dans *Paramètres > Bluetooth et appareils*, ouvre tes Buds, désactive « Utiliser l'audio LE lorsqu'il est disponible », puis *Déconnecter* et *Connecter*. |
| « Les Buds refusent la liaison » | Ferme l'appli Galaxy Buds de Samsung (ou GalaxyBudsClient) : une seule appli à la fois peut piloter les écouteurs. |
| L'icône n'apparaît pas | Windows 11 range les nouvelles icônes sous la flèche ^ près de l'horloge : glisse-la dans la barre des tâches. |
| Autre souci | *Réglages > Ouvrir le journal* : le fichier `%APPDATA%\Nopp\nopp.log` raconte les échanges avec les écouteurs. |

<p align="center"><img src="docs/reglages.png" width="420" alt="Les réglages de Nopp"></p>

## Comment ça marche

Les Galaxy Buds ont un canal série Bluetooth (RFCOMM) que l'appli Galaxy Wearable utilise pour les réglages. Nopp s'y connecte avec les sockets Bluetooth de Windows et échange de petites trames : `FD`, taille, identifiant, données, CRC-16, `DD`.

- Le mode se change avec le message `0x78` (0 = désactivé, 1 = réduction de bruit, 2 = son ambiant).
- Sur les Buds2 Pro, le volume du son ambiant passe par la personnalisation du son ambiant (`0x82`, de −2 à +2) et l'option « très fort » (`0x96`).
- L'état complet (batteries, port, mode) arrive dès la connexion (`0x61`), puis à chaque changement.

Le protocole a été documenté par le projet libre [GalaxyBudsClient](https://github.com/timschneeb/GalaxyBudsClient) ; le code de Nopp est écrit à part. Nopp n'est ni affilié à Samsung ni soutenu par Samsung.

## Compiler soi-même

Rien à installer : Windows contient déjà le compilateur C#. Télécharge le code, puis double-clique sur **build.bat**, qui crée `Nopp.exe` dans le même dossier.

| Dossier | Contenu |
|---|---|
| `src/` | le code de l'appli (C#, WinForms) |
| `tests/` | les tests du protocole, vérifiés sur une vraie trame envoyée par des Buds2 Pro |
| `tools/` | le script qui dessine l'icône |
| `docs/` | les captures |

## Versions

L'historique est dans [CHANGELOG.md](CHANGELOG.md).
