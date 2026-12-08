# Guide de Déploiement en Production - StayCozy

Ce guide détaille la mise en production de **StayCozy** :
- **Backend API (.NET 8 / GraphQL / REST) :** Déployé sur **Google Cloud Run**.
- **Base de données :** **PostgreSQL (Neon)** avec migrations EF Core (`Npgsql`).
- **Médias :** **Cloudinary** (upload sécurisé via `/api/upload/images`).
- **Frontend React (Vite) :** Déployé sur **Vercel**.

---

## 🏗️ 1. Architecture de Production

| Composant | Rôle | Plateforme |
| :--- | :--- | :--- |
| **Backend API** | GraphQL (`/graphql`), Upload (`/api/upload/images`), Webhooks Stripe, Healthcheck (`/health`) | **Google Cloud Run** |
| **Base de données** | PostgreSQL serverless managé (`Npgsql.EntityFrameworkCore.PostgreSQL`) | **Neon** |
| **Médias** | Stockage et optimisation des photos des logements | **Cloudinary** |
| **Frontend** | Interface React + Vite + Apollo Client | **Vercel** |

---

## 🐘 2. Base de données PostgreSQL (Neon) & Migrations EF Core

1. Récupérez votre chaîne de connexion **Pooled** depuis votre projet [Neon Console](https://console.neon.tech/app/projects/rapid-dream-89568947/) (bouton **Connect**).
2. Appliquez la migration initiale `InitialPostgres` sur votre base Neon depuis votre poste local :

```powershell
cd backend/AirbnbClone.Api
$env:ConnectionStrings__DefaultConnection="<VOTRE_CHAINE_NEON_POOLED_AVEC_SSL>"
dotnet ef database update
```

> [!NOTE]
> Au démarrage du conteneur sur Cloud Run, `DbInitializer.InitializeAsync` exécute également `MigrateAsync()` et alimente la base si elle est vide (comptes de démonstration et 8 logements initiaux).

---

## ☁️ 3. Déploiement du Backend sur Google Cloud Run

> [!TIP]
> **Région recommandée (Always Free) :** Choisissez **`us-central1` (Iowa)** pour bénéficier du quota gratuit mensuel de Google Cloud Run (2 millions de requêtes/mois).

### Option A — Via la Console Google Cloud (sans installer `gcloud` en local)
1. Poussez votre code propre sur GitHub (après avoir nettoyé `node_modules` si besoin : `git rm -r --cached frontend/node_modules`).
2. Ouvrez [Google Cloud Run](https://console.cloud.google.com/run) et cliquez sur **Déployer un conteneur** → **Déployer en continu à partir d'un dépôt**.
3. Connectez votre dépôt GitHub et configurez le build :
   - **Branche :** `^main$`
   - **Type de build :** `Dockerfile`
   - **Emplacement source :** `/backend/Dockerfile` *(contexte `/backend`)*
4. Paramètres du service :
   - **Nom du service :** `staycozy-api`
   - **Région :** `us-central1` *(Always Free)*
   - **Authentification :** **Autoriser les appels non authentifiés**
   - **Port du conteneur :** `8080`
5. Onglet **Variables et secrets** — ajoutez :
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `ConnectionStrings__DefaultConnection` = `<CHAINE_NEON_SSL_REQUIRE>`
   - `Jwt__Key` = `<CLE_SECRETE_32_CARACTERES_MIN>`
   - `Jwt__Issuer` = `StayCozyApi`
   - `Jwt__Audience` = `StayCozyClient`
   - `Cloudinary__CloudName` = `<VOTRE_CLOUD_NAME>`
   - `Cloudinary__ApiKey` = `<VOTRE_API_KEY>`
   - `Cloudinary__ApiSecret` = `<VOTRE_API_SECRET>`
   - `FrontendUrl` = `https://votre-app.vercel.app`
6. Cliquez sur **Créer** et notez l'URL HTTPS générée (`https://staycozy-api-xxxx.a.run.app`).

### Option B — Via Google Cloud CLI (`gcloud`)
Depuis le dossier `backend/` (où se trouve le `Dockerfile`) :

```bash
cd backend

gcloud run deploy staycozy-api \
  --source . \
  --region us-central1 \
  --platform managed \
  --allow-unauthenticated \
  --port 8080 \
  --set-env-vars "ASPNETCORE_ENVIRONMENT=Production,FrontendUrl=https://votre-app.vercel.app,Jwt__Issuer=StayCozyApi,Jwt__Audience=StayCozyClient" \
  --set-env-vars "ConnectionStrings__DefaultConnection=<CHAINE_NEON_SSL_REQUIRE>" \
  --set-env-vars "Jwt__Key=<CLE_SECRETE_32_CARACTERES_MIN>" \
  --set-env-vars "Cloudinary__CloudName=<CLOUD_NAME>,Cloudinary__ApiKey=<API_KEY>,Cloudinary__ApiSecret=<API_SECRET>"
```

### Vérification après déploiement
- **Healthcheck :** `https://<URL_CLOUD_RUN>/health`
- **Endpoint GraphQL & IDE :** `https://<URL_CLOUD_RUN>/graphql`

---

## ▲ 4. Déploiement du Frontend sur Vercel

1. Importez le dépôt sur [vercel.com](https://vercel.com).
2. Définissez le **Root Directory** sur `frontend`.
3. Ajoutez la variable d'environnement suivante dans les paramètres Vercel :
   - `VITE_BACKEND_URL` = `https://<URL_CLOUD_RUN>` *(sans slash final)*
4. Déployez le projet, puis vérifiez que `FrontendUrl` sur Cloud Run correspond exactement à l'URL Vercel générée (ex. `https://votre-app.vercel.app`).
