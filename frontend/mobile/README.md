# Anatomia AR · Mobile

Application React du parcours Anatomia AR pour les écrans de téléphone. L’interface privilégie la navigation inférieure, les commandes tactiles et des fiches en plein écran.

## Démarrage

Depuis la racine du dépôt :

```sh
npm install
npm run dev:mobile
```

La connexion de démonstration accepte `lina` / `anatomia`. Tu peux également continuer comme invité. Les comptes, organes découverts, résultats du quiz, badges et réglages restent dans `localStorage` sur cet appareil.

## Parcours disponible

Connexion simulée, profils, consentement informatif, formation en quatre étapes, préférences, catalogue respiratoire, choix du mode, placement AR illustré, exploration interactive, mission de l’air, quiz, correction et suivi de progression.

Les cinq organes du parcours respiratoire sont représentés par des géométries temporaires. La scène prend en charge rotation, déplacement, zoom, couches, isolation et masquage. Un schéma SVG interactif sert de solution de secours quand WebGL est indisponible.

## Commandes

```sh
npm run dev:mobile
npm run build --workspace anatomia-mobile
npm test
```

La réalité augmentée, la réalité virtuelle, la caméra, l’authentification et les données de compte sont simulées. Aucune valeur secrète n’est nécessaire dans un fichier `.env`.
