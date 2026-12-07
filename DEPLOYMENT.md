# Guide de Déploiement en Production - StayCozy

Ce guide détaille la mise en production de **StayCozy** :
- **Backend API (.NET 8 / GraphQL / REST) :** Déployé sur **Google Cloud Run**.
- **Base de données :** **PostgreSQL (Neon)** avec migrations EF Core (`Npgsql`).
- **Médias :** **Cloudinary** (upload via `/api/upload/images`).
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

1. Créez un projet sur [neon.tech](https://neon.tech) et récupérez votre chaîne de connexion PostgreSQL (ex. `postgresql://neondb_owner:PASSWORD@ep-xxx.aws.neon.tech/neondb?sslmode=require`).
2. Appliquez la migration initiale `InitialPostgres` directement sur votre base Neon depuis votre poste local :

```powershell
cd backend/AirbnbClone.Api
$env:ConnectionStrings__DefaultConnection="postgresql://neondb_owner:PASSWORD@ep-xxx.aws.neon.tech/neondb?sslmode=require"
dotnet ef database update
```

> [!NOTE]
> Au démarrage du conteneur sur Cloud Run, `DbInitializer.InitializeAsync` exécute également `MigrateAsync()` et alimente la base si elle est vide (comptes de démonstration et 8 logements initiaux).

---

## ☁️ 3. Déploiement du Backend sur Google Cloud Run

Depuis le dossier `backend/` (là où se trouve le `Dockerfile`) :

```bash
cd backend

gcloud run deploy staycozy-api \
  --source . \
  --region europe-west1 \
  --platform managed \
  --allow-unauthenticated \
  --port 8080 \
  --set-env-vars "ASPNETCORE_ENVIRONMENT=Production,FrontendUrl=https://staycozy.vercel.app,Jwt__Issuer=StayCozyApi,Jwt__Audience=StayCozyClient" \
  --set-env-vars "ConnectionStrings__DefaultConnection=postgresql://neondb_owner:PASSWORD@ep-xxx.aws.neon.tech/neondb?sslmode=require" \
  --set-env-vars "Jwt__Key=VOTRE_CLE_SECRETE_JWT_32_CARACTERES_MINIMUM" \
  --set-env-vars "Cloudinary__CloudName=VOTRE_CLOUD_NAME,Cloudinary__ApiKey=VOTRE_API_KEY,Cloudinary__ApiSecret=VOTRE_API_SECRET"
```

### Vérification après déploiement
- **Healthcheck :** `https://<URL_CLOUD_RUN>/health`
- **Endpoint GraphQL & IDE :** `https://<URL_CLOUD_RUN>/graphql`

---

## ▲ 4. Déploiement du Frontend sur Vercel

1. Importez le dépôt sur [vercel.com](https://vercel.com).
2. Définissez le **Root Directory** sur `frontend`.
3. Ajoutez la variable d'environnement suivante dans les paramètres Vercel :
   - `VITE_BACKEND_URL` = `https://<URL_CLOUD_RUN>` (sans slash final)
4. Déployez le projet, puis assurez-vous que `FrontendUrl` sur Cloud Run correspond exactement à l'URL Vercel générée (ex. `https://votre-app.vercel.app`).
