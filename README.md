# Anatomia AR

Monorepo du projet Anatomia AR : application Unity et interfaces React adaptées au mobile et à l’iPad.

## Structure

- `apiUnity/` : projet Unity, ses scènes, ses ressources et sa documentation.
- `frontend/mobile/` : interface React mobile.
- `frontend/ipad/` : interface React pour iPad avec mise en page tablette.

## Démarrer le frontend

Prérequis : Node.js et npm. Depuis la racine :

```sh
npm install
npm run dev:mobile
# ou
npm run dev:ipad
```

Compte de démonstration : `lina` / `anatomia`, ou choisir le mode invité. La connexion, la 3D, l’AR/VR et les données de progression sont simulées côté navigateur. Aucun backend, compte réel ou accès caméra n’est utilisé.

```sh
npm run build
npm test
```

La progression est conservée localement dans le navigateur. Les guides détaillés se trouvent dans [frontend](frontend/README.md) et [apiUnity](apiUnity/README.md).
