# Anatomia AR · iPad

Application React du parcours Anatomia AR, adaptée à la tablette. En paysage, elle garde la barre latérale, affiche les catalogues en grille et associe la scène 3D à son panneau d’informations. En portrait, la disposition se réorganise pour conserver des cibles tactiles confortables.

## Démarrage

Depuis la racine du dépôt :

```sh
npm install
npm run dev:ipad
```

Compte de démonstration : `lina` / `anatomia`. Le mode invité est également disponible. La progression et les préférences sont enregistrées localement dans le navigateur.

## Commandes

```sh
npm run dev:ipad
npm run build --workspace anatomia-ipad
```

Le modèle anatomique est une scène React Three Fiber simplifiée. La version tablette ne demande aucune permission caméra et présente l’AR/VR sous forme de simulations. Aucun fichier `.env` ni backend n’est requis.
