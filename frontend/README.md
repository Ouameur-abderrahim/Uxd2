# Interfaces React

`mobile/` et `ipad/` sont deux applications Vite autonomes qui partagent les mêmes fonctionnalités pédagogiques. La version iPad conserve une navigation latérale et une disposition tablette en paysage.

Depuis la racine du dépôt :

```sh
npm install
npm run dev:mobile
npm run dev:ipad
npm run build
npm test
```

Chaque application propose une connexion simulée, des profils, une formation, le catalogue respiratoire, un modèle React Three Fiber, les modes AR/VR simulés, une mission, un quiz à cinq formats, les résultats, les badges et le suivi local via localStorage.

Les données d’exemple sont dans `src/data/`. L’état global est géré avec Zustand. Pour remplacer le modèle géométrique par un GLB/GLTF, consulter `mobile/README.md`.
