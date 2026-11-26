# Guide de Déploiement en Production - StayCozy

Ce guide détaille la mise en production de **StayCozy** :
- **Backend API & GraphQL :** Déployé sur **Oracle Cloud Infrastructure (OCI)** via Docker Compose.
- **Base de données :** **PostgreSQL** en production (avec maintien de **SQL Server LocalDB** en local).
- **Frontend React (Vite) :** Déployé sur **Vercel**.

---

## 🏗️ 1. Architecture Multi-Environnements

| Composant | Local / Développement | Production |
| :--- | :--- | :--- |
| **Base de données** | **SQL Server LocalDB** (`(localdb)\mssqllocaldb`) | **PostgreSQL 16** (`Npgsql.EntityFrameworkCore.PostgreSQL`) |
| **Backend** | .NET 8 Kestrel (`http://localhost:5193`) | Conteneur Docker Linux sur **Oracle Cloud** |
| **Frontend** | React + Vite (`http://localhost:5173` ou `5174`) | **Vercel Edge Network** (`https://staycozy.vercel.app`) |
| **Cache** | Redis local (fallback gracieux si éteint) | Conteneur Redis 7 persistant |
| **Variables d'API** | URLs localhost par défaut | Injectées dynamiquement (`VITE_BACKEND_URL`) |

> [!NOTE]
> Le backend détecte automatiquement le moteur de base de données :
> - Si la chaîne de connexion ou la variable `DatabaseProvider` indique `PostgreSQL` (ou contient `Host=` / `postgres://`), il bascule automatiquement sur PostgreSQL.
> - En environnement local sans configuration particulière, il continue d'utiliser **SQL Server**.

---

## ☁️ 2. Déploiement du Backend sur Oracle Cloud (OCI)

### Option Recommandée : Machine Virtuelle OCI Compute (Toujours Gratuite / Always Free)
Oracle Cloud propose des instances gratuites à vie (ex: VM standard ou ARM Ampere jusqu'à 4 OCPUs et 24 Go de RAM).

#### Étape 2.1 : Préparer l'instance Oracle Cloud
1. Connectez-vous à votre console **Oracle Cloud Infrastructure**.
2. Créez une instance **Compute** (Ubuntu 22.04 LTS ou Oracle Linux 8/9).
3. Connectez-vous en SSH à votre instance :
   ```bash
   ssh -i ~/.ssh/id_rsa ubuntu@<IP_PUBLIQUE_ORACLE_CLOUD>
   ```
4. Installez Docker et Docker Compose :
   ```bash
   sudo apt-get update
   sudo apt-get install -y docker.io docker-compose-v2 git
   sudo usermod -aG docker $USER
   newgrp docker
   ```

#### Étape 2.2 : Ouvrir les ports dans la Security List d'Oracle Cloud
1. Dans la console OCI, naviguez vers **Networking > Virtual Cloud Networks (VCN)**.
2. Cliquez sur votre VCN puis sur la **Default Security List**.
3. Ajoutez une **Ingress Rule** :
   - **Source CIDR :** `0.0.0.0/0`
   - **IP Protocol :** `TCP`
   - **Destination Port Range :** `80, 443, 5193`
4. Sur la machine virtuelle, ouvrez également le pare-feu local (iptables / ufw) :
   ```bash
   sudo iptables -I INPUT 6 -m state --state NEW -p tcp --dport 5193 -j ACCEPT
   sudo netfilter-persistent save  # ou sudo ufw allow 5193/tcp
   ```

#### Étape 2.3 : Cloner le projet et configurer les variables
```bash
git clone <URL_DE_VOTRE_DEPOT_GIT> staycozy
cd staycozy

# Créer votre fichier d'environnement de production
cp .env.prod.example .env
nano .env
```
Renseignez les valeurs suivantes dans le fichier `.env` :
- `DB_PASSWORD` : Mot de passe sécurisé pour PostgreSQL.
- `FRONTEND_URL` : URL Vercel de votre frontend (ex: `https://votre-projet.vercel.app`).
- `JWT_SECRET_KEY` : Clé de chiffrement JWT d'au moins 32 caractères.

#### Étape 2.4 : Lancer les conteneurs de production
```bash
docker compose -f docker-compose.prod.yml up -d --build
```
Les conteneurs suivants démarrent :
- `staycozy_postgres` : PostgreSQL 16 avec données persistantes dans un volume `postgres_data`.
- `staycozy_redis` : Cache Redis 7 persistant.
- `staycozy_api` : L'API .NET 8 qui initialise automatiquement les tables et le seeding PostgreSQL.

#### Étape 2.5 : Vérifier le statut de l'API
```bash
curl http://localhost:5193/health
```
Réponse attendue :
```json
{
  "status": "Healthy",
  "app": "StayCozy API",
  "databaseProvider": "PostgreSQL",
  "timestamp": "2026-11-26T..."
}
```

---

## ▲ 3. Déploiement du Frontend sur Vercel

Le frontend est entièrement configuré avec `vercel.json` pour la gestion des routes SPA (Single Page Application).

### Étape 3.1 : Déployer via le Dashboard Vercel
1. Rendez-vous sur [vercel.com](https://vercel.com) et connectez votre compte GitHub / GitLab.
2. Cliquez sur **Add New > Project** et importez votre dépôt.
3. Configurez le projet :
   - **Framework Preset :** `Vite`
   - **Root Directory :** Cliquez sur `Edit` et sélectionnez `frontend`.
   - **Build Command :** `npm run build` *(par défaut)*
   - **Output Directory :** `dist` *(par défaut)*
4. **Environment Variables :** Ajoutez la variable suivante :
   - **Key :** `VITE_BACKEND_URL`
   - **Value :** `http://<IP_ORACLE_CLOUD>:5193` (ou votre nom de domaine `https://api.votredomaine.com`)
5. Cliquez sur **Deploy**.

---

## 🔒 4. Configuration CORS & Nom de Domaine (Optionnel mais recommandé)

Si vous associez un domaine ou sous-domaine personnalisé :
1. Créez un nom de domaine pointant vers l'IP de votre VM Oracle Cloud (ex: `api.votredomaine.com`).
2. Pour sécuriser les appels en HTTPS, installez un reverse-proxy Nginx avec Certbot (Let's Encrypt) :
   ```bash
   sudo apt install -y nginx certbot python3-certbot-nginx
   sudo certbot --nginx -d api.votredomaine.com
   ```
3. Mettez à jour `FRONTEND_URL` dans votre `.env` sur Oracle Cloud et `VITE_BACKEND_URL` sur Vercel.

---

## 🧪 5. Vérification End-to-End

1. Ouvrez l'URL Vercel générée (`https://staycozy.vercel.app`).
2. Ouvrez l'inspecteur du navigateur (Console & Onglet Réseau) :
   - Les requêtes GraphQL doivent cibler votre backend Oracle Cloud et répondre en `200 OK`.
3. Cliquez sur **Connexion** :
   - Connectez-vous avec l'un des comptes de test (`guest@airbnb.com` ou `host@airbnb.com`, mot de passe `Airbnb123!`).
   - L'authentification JWT s'effectue directement sur votre base de données PostgreSQL de production.
