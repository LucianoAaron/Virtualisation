# Atomia : guide d'installation et d'utilisation en classe

Atomia est un laboratoire de chimie en réalité virtuelle pour les casques **Meta Quest** (Quest 2, Quest 3, Quest 3S, Quest Pro).
Les élèves y construisent des atomes, des molécules et des cristaux, réalisent des réactions et relèvent des défis notés en étoiles.

L'application n'est pas sur la boutique Meta : on l'installe à partir d'un fichier, **Atomia.apk**, depuis un ordinateur.
Cette opération s'appelle le « sideloading ». Elle se fait une seule fois par casque, puis à chaque nouvelle version.

---

## 1. Ce qu'il faut

- Le fichier **Atomia.apk** (environ 140 Mo).
- Un ordinateur Windows ou Mac.
- Un câble USB-C capable de transférer des données (celui du casque convient).
- Le téléphone sur lequel l'application **Meta Horizon** gère le casque.
- Un compte Meta « développeur ». Il est gratuit : c'est lui qui permet d'installer des applications hors de la boutique.

## 2. Activer le mode développeur (une fois par casque)

1. Sur un ordinateur, ouvrez **developers.meta.com**, connectez-vous avec le compte Meta du casque et créez une « organisation »
   (n'importe quel nom, par exemple celui de l'établissement). Il faudra peut-être confirmer le compte par SMS.
2. Sur le téléphone, ouvrez l'application **Meta Horizon** : **Appareils**, choisissez le casque, puis
   **Paramètres du casque**, **Mode développeur**, et activez-le.
3. Redémarrez le casque.

## 3. Installer Atomia

La méthode la plus simple est le logiciel gratuit **Meta Quest Developer Hub** (MQDH), proposé par Meta pour Windows et Mac.
Le logiciel **SideQuest** fonctionne aussi.

1. Installez Meta Quest Developer Hub sur l'ordinateur et connectez-vous avec le même compte Meta.
2. Branchez le casque à l'ordinateur avec le câble, puis mettez le casque sur la tête :
   acceptez **« Autoriser le débogage USB »** (cochez « Toujours autoriser depuis cet ordinateur »).
3. Dans Meta Quest Developer Hub, le casque apparaît dans **Device Manager**.
   Faites glisser **Atomia.apk** dans la zone **Apps** (ou cliquez sur **Install APK**). Attendez la fin de l'installation (une minute environ).

Pour ceux qui utilisent la ligne de commande : `adb install -r Atomia.apk`.

### Lancer l'application

Dans le casque : **Bibliothèque**, puis le filtre en haut à droite **Sources inconnues**. **Atomia** s'y trouve.

### Si une ancienne version « Virtual Chimie » est installée

Les versions de test s'appelaient « Virtual Chimie ». Atomia est une nouvelle application : elle s'installe **à côté** et ne remplace pas l'ancienne.
Désinstallez l'ancienne : **Bibliothèque**, **Sources inconnues**, les trois points à côté de **Virtual Chimie**, puis **Désinstaller**.

Attention : la liste des élèves, les scores et le code enseignant de l'ancienne version ne sont pas repris. Il faut les saisir de nouveau dans Atomia.

### Mettre à jour Atomia

Installez le nouveau fichier Atomia.apk de la même façon. **Il ne faut pas désinstaller Atomia avant** : la liste des élèves, les scores et les réglages sont conservés.
Désinstaller Atomia efface toutes ces données.

---

## 4. Le mode enseignant

Le mode enseignant règle ce que voient les élèves. On l'ouvre ainsi : bouton **Menu** de la manette, **Défis**, puis le bouton **Enseignant** sous les niveaux.

- **Code d'accès : 1234 au départ.** Changez-le dès la première utilisation (bouton **Changer le code**), sinon les élèves le trouveront vite.
- **Niveau des défis** : au choix de l'élève, ou imposé (Collège, Lycée, Expert).
- **Éléments du tableau** : les 118 éléments, ou seulement ceux du programme du collège ou du lycée (un clic sur une autre case affiche « pas au programme de cette séance »).
- **Défis proposés** : visez un défi pour le retirer ou le remettre.
- **Tutoriel de prise en main au lancement** : la première fois seulement, à chaque lancement, ou jamais.
- **Fluidité** (affiche les images par seconde) et **Effacer les scores**.
- **Élèves** : la liste de la classe (voir ci-dessous).

Ces réglages sont gardés **dans chaque casque**. Avec plusieurs casques, il faut faire les réglages sur chacun.

## 5. La liste des élèves

Quand une liste existe, chaque élève choisit son prénom au lancement. Ses étoiles sont enregistrées à son nom.

### Saisir les prénoms dans le casque

**Mode enseignant**, **Élèves**, **Ajouter des élèves**, puis le clavier virtuel.

### Importer une liste depuis l'ordinateur (plus rapide)

1. Préparez la liste dans un tableur (Excel, LibreOffice…) : une colonne **Prénom**, ou deux colonnes **Nom** et **Prénom**, une ligne par élève.
   Enregistrez-la au format **CSV** (dans Excel : **Enregistrer sous**, **CSV UTF-8**). Une simple liste en texte (.txt), un prénom par ligne, convient aussi.
2. Donnez au fichier un nom qui commence par **eleves**, **classe** ou **liste**. Exemple : `classe 5eA.csv`.
3. Lancez Atomia une première fois sur le casque, puis quittez-la : cela crée le dossier d'échange.
4. Branchez le casque à l'ordinateur. Dans le casque, acceptez **« Autoriser l'accès aux données »**.
5. Sur l'ordinateur, ouvrez le casque comme une clé USB, puis le dossier :
   **Espace de stockage partagé interne › Android › data › com.virtualchimie.labo › files**
   (sur Mac, utilisez l'application gratuite *Android File Transfer* ou Meta Quest Developer Hub).
   Un fichier **LISEZ-MOI.txt** s'y trouve déjà. Copiez-y votre liste.
6. Dans le casque : **Mode enseignant**, **Élèves**, **Importer une liste**.
   Atomia indique combien d'élèves ont été ajoutés. Les prénoms déjà présents ne sont pas ajoutés deux fois.

## 6. Récupérer les résultats (fichier Excel)

1. Dans le casque : **Mode enseignant**, **Élèves**, **Exporter (Excel)**.
2. Branchez le casque à l'ordinateur et ouvrez le même dossier qu'au point 5.
   Un fichier **resultats_date_heure.xlsx** y est apparu. Copiez-le sur l'ordinateur.

Le fichier donne, pour chaque élève, le nombre de défis réussis et d'étoiles par niveau, puis les étoiles de chaque défi (0 à 3).
Si le fichier n'apparaît pas tout de suite, débranchez puis rebranchez le câble.

Avec plusieurs casques, chaque casque a ses propres scores : exportez les résultats de chacun.

---

## 7. Conseils pour la séance

- **Espace** : environ 2 m × 2 m dégagés par élève. Au premier lancement, le casque demande de tracer la zone de jeu (la « limite »).
- **Durée** : 20 à 30 minutes par élève et par séance suffisent. Prévoyez des pauses pour ceux qui se sentent mal à l'aise.
- **Charge** : un casque tient environ 2 heures. Rechargez-les entre les séances.
- **Hygiène** : nettoyez la mousse et les manettes avec une lingette sans alcool, et les lentilles avec un chiffon microfibre sec.
- **Premier lancement** : un tutoriel apprend à se déplacer, à attraper un atome et à utiliser le menu. Le mode enseignant permet de le remontrer à chaque lancement (pratique quand les élèves se passent le casque) ou de le supprimer.
- **Pendant l'activité**, le bouton **Menu** de la manette met en pause et ouvre le menu (Visualiser un atome, Réaliser une liaison, Réactions, Défis, Quitter).
- **Sans manettes**, Atomia se joue aussi avec les mains : on vise avec la main et on **pince le pouce et l'index** pour appuyer ou attraper.
  Pour ouvrir le menu, tourner la **paume gauche vers soi** puis pincer. Avec les mains, on se déplace en marchant réellement dans la zone de jeu
  (le joystick n'existe pas) : les manettes restent plus pratiques pour une première séance.
- **Projection** : pour que la classe voie ce que voit l'élève, utilisez la fonction **Partager / Caster** du casque vers un téléphone, une tablette ou un ordinateur.
- Atomia fonctionne **sans Internet** et ne collecte aucune donnée. Les prénoms et les scores restent dans le casque.

## 8. En cas de problème

| Problème | Solution |
|---|---|
| Atomia n'apparaît pas dans la Bibliothèque | Choisissez le filtre **Sources inconnues** en haut à droite. |
| L'ordinateur ne voit pas le casque | Mettez le casque sur la tête et acceptez la demande d'accès (débogage USB ou accès aux données). Essayez un autre câble : certains ne font que charger. |
| Le dossier `com.virtualchimie.labo` n'existe pas | Lancez Atomia une fois dans le casque, puis rebranchez le câble. |
| « Aucune liste trouvée » à l'import | Vérifiez que le nom du fichier commence par eleves, classe ou liste et qu'il se termine par .csv ou .txt. |
| Code enseignant oublié | Désinstallez puis réinstallez Atomia : le code revient à 1234, mais la liste et les scores sont effacés. Pensez à exporter les résultats avant. |
| Les manettes ne répondent plus | Rallumez-les (bouton Meta) ou changez les piles. |
