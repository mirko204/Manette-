# Manette 8 bits

Application Windows qui lit une manette 8BitDo branchée en USB et la recopie sur une manette
Xbox 360 virtuelle. Un bouton active ou désactive le **mode 8 bits** sur les deux sticks.

- **Mode 8 bits activé** : chaque axe (LX, LY, RX, RY) est limité à 256 niveaux (−128 à 127).
  Le niveau 0 vaut exactement 0, donc le centre reste neutre. Les extrêmes restent −32768 et 32767.
- **Mode 8 bits désactivé** : les sticks sont transmis tels quels.
- Les boutons (y compris Guide) et les gâchettes sont toujours transmis sans modification.
- La vibration demandée par le jeu est renvoyée vers la manette physique.
- L'onglet **Écran de test** affiche, pour chaque axe, la valeur lue sur la manette, le niveau 8 bits,
  la valeur envoyée au jeu et l'écart. Deux vues montrent la position des sticks : le cercle gris
  correspond à l'entrée et le point bleu à la sortie.

Raccourci : **F8** (fenêtre au premier plan) bascule le mode 8 bits.

## Fonctionnement

```
8BitDo (USB, mode X-input) ──XInput──► Manette8Bits.exe ──ViGEmBus──► manette Xbox 360 virtuelle ──► jeu
                                  ▲
                    HidHide masque la vraie manette aux jeux
```

Sans HidHide, le jeu verrait deux manettes : la vraie (non modifiée) et la virtuelle.

## 1. Installer les pilotes

Ces deux pilotes ont été écrits par Nefarius Software Solutions. Ils sont gratuits et open source.

### ViGEmBus (manette Xbox virtuelle) : obligatoire

1. Téléchargez le dernier installateur `ViGEmBus_…_x64_x86_arm64.exe` sur
   https://github.com/nefarius/ViGEmBus/releases
2. Lancez-le et acceptez l'installation du pilote.
3. Redémarrez Windows si l'installateur le demande.

ViGEmBus n'est plus développé, mais la version 1.22 fonctionne toujours sous Windows 10 et 11.
C'est le pilote utilisé par DS4Windows, Steam et d'autres outils du même genre.

### HidHide (masquer la vraie manette) : fortement recommandé

1. Téléchargez le dernier installateur `HidHide_…_x64.exe` sur
   https://github.com/nefarius/HidHide/releases
2. Installez-le, puis redémarrez Windows.
3. Ouvrez **HidHide Configuration Client** :
   - onglet **Applications** : cliquez sur `+` et ajoutez `Manette8Bits.exe` pour que l'application
     puisse encore lire la manette ;
   - onglet **Devices** : cochez la manette 8BitDo (par exemple « Controller (8BitDo …) » ou
     « Xbox 360 Controller for Windows »), puis cochez **Enable device hiding**.

Pour annuler, décochez **Enable device hiding**.

## 2. Préparer la manette

Branchez la manette en USB et mettez-la en **mode X-input**. La méthode dépend du modèle : sélecteur
de mode sur « X », ou combinaison de touches au démarrage (souvent Start + X). Reportez-vous au manuel
de votre manette. L'application ne lit pas les modes D-input et Switch. Elle le signale quand elle
détecte une 8BitDo en USB (VID 2DC8) qu'elle ne parvient pas à lire en XInput.

## 3. Obtenir le fichier .exe

### Option A : avec le SDK .NET (Windows)

1. Installez le **SDK .NET 10** : https://dotnet.microsoft.com/download/dotnet/10.0
   (ou, dans un terminal : `winget install Microsoft.DotNet.SDK.10`).
2. Ouvrez un terminal dans le dossier du projet et lancez :

   ```powershell
   dotnet publish src/Manette8Bits/Manette8Bits.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
   ```

3. Le fichier `publish\Manette8Bits.exe` est autonome : il fonctionne sur un PC où .NET n'est pas
   installé. Vous pouvez le copier où vous voulez.

Le fichier pèse environ 50 Mo. Pour obtenir un exe beaucoup plus petit (environ 800 Ko), il faut que le **.NET Desktop Runtime 10**
soit installé sur le PC :

```powershell
dotnet publish src/Manette8Bits/Manette8Bits.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

### Option B : avec Visual Studio 2026

Ouvrez `src/Manette8Bits/Manette8Bits.csproj` (charge de travail « Développement .NET Desktop »).
Ensuite, clic droit sur le projet, **Publier**, cible **Dossier**. Réglez *Mode de déploiement :
autonome*, *Runtime : win-x64* et cochez *Produire un fichier unique*.

### Option C : sans rien installer (GitHub Actions)

À chaque push, le workflow `.github/workflows/build.yml` compile l'exe sur un serveur Windows.
Le fichier se télécharge dans l'onglet **Actions** du dépôt : ouvrez la dernière exécution, puis la
section **Artifacts**, et téléchargez `Manette8Bits-win-x64`.

## 4. Utilisation

1. Branchez la manette, puis lancez `Manette8Bits.exe`. Les droits administrateur ne sont pas
   nécessaires.
2. Dans l'onglet **État**, vérifiez trois choses : ViGEmBus est « OK », la 8BitDo est détectée et
   une manette est lue.
3. Activez le mode 8 bits avec le bouton en haut ou avec F8.
4. Vérifiez le résultat dans l'onglet **Écran de test**, puis lancez le jeu en laissant
   l'application ouverte.

Le menu **Source** choisit la manette lue. En mode automatique, l'application prend une 8BitDo si
elle en voit une (VID 2DC8). Sinon, elle prend la première manette XInput qui n'est pas la manette
virtuelle. Si votre 8BitDo s'annonce comme une manette Xbox 360 Microsoft, choisissez son slot à la
main.

## Détail du mode 8 bits

Pour une valeur d'axe `v` (de −32768 à 32767) :

| `v`                | niveau `n` = arrondi de …  | valeur envoyée        |
|--------------------|----------------------------|-----------------------|
| `v < 0`            | `v / 256`                  | `n × 256`             |
| `v ≥ 0`            | `v × 127 / 32767`          | `n × 32767 / 127`     |

Le niveau est borné entre −128 et 127, ce qui donne exactement 256 valeurs de sortie possibles.
Cette fonction est appliquée indépendamment à chaque axe. Elle se trouve dans
`src/Manette8Bits/StickQuantizer.cs`.

## Dépannage

- **« Pilote ViGEmBus introuvable »** : installez ViGEmBus, puis relancez l'application.
- **Manette lue : « Aucune »** : vérifiez le mode X-input. Si HidHide est actif, vérifiez aussi
  que `Manette8Bits.exe` figure dans sa liste d'applications. Si vous avez déplacé l'exe, ajoutez
  le nouveau chemin.
- **Le jeu réagit deux fois ou ignore le mode 8 bits** : il lit la vraie manette. Activez le
  masquage dans HidHide.
- **Contrôle rapide** : `Win + R`, puis `joy.cpl`, affiche les manettes vues par Windows.

## Code source

| Fichier | Rôle |
|---|---|
| `src/Manette8Bits/ControllerBridge.cs` | Boucle d'environ 1000 Hz : lecture XInput, mode 8 bits, envoi à ViGEm, vibration |
| `src/Manette8Bits/StickQuantizer.cs` | Conversion d'un axe en 256 niveaux |
| `src/Manette8Bits/XInput.cs` | Appels à `xinput1_4.dll` (état, VID/PID, vibration) |
| `src/Manette8Bits/UsbDetector.cs` | Détection USB des périphériques 8BitDo (WMI) |
| `src/Manette8Bits/MainForm.cs` | Fenêtre : état, bouton 8 bits, écran de test |
| `src/Manette8Bits/StickView.cs` | Dessin de la position des sticks |
