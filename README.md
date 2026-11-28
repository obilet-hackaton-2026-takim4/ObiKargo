# ObiKargo

Otobüs firmalarının seferlerindeki boş bagaj kapasitesiyle duraklar arasında kargo taşıdığı bir hizmet. Hackathon projesidir: firma, sefer ve kişi verilerinin tamamı kurgusaldır, ödeme ekranı gerçek bir ödeme almaz.

## Parçalar

| Klasör | İçerik |
| --- | --- |
| `api/` | .NET 10 Web API, SQL Server, arka plan simülasyonu |
| `web/` | Müşteri sitesi (React + Vite) |
| `admin/` | Yönetim paneli (React + Vite) |
| `docs/plan/` | Kapsam, alan modeli ve üç kolun iş listeleri |
| `docs/api/openapi.json` | API sözleşmesi (üretilir) |

## Çalıştırma

```bash
cp .env.example .env
docker compose up -d --build            # SQL Server + API: http://localhost:8080/swagger
cd web && npm ci && npm run dev         # http://localhost:5173
cd admin && npm ci && npm run dev       # http://localhost:5174
```

Her şeyi konteynerde çalıştırmak için: `docker compose --profile full up -d --build` (web 8081, admin 8082).

Demo yönetici girişi: `admin@obikargo.test` / `Admin123!`. Diğer kullanıcılar `docs/plan/00-ortak.md` içinde.

## Test

```bash
dotnet test api/ObiKargo.slnx
cd web && npm run lint && npm run build
cd admin && npm run lint && npm run build
```

## Katkı

Önce `CLAUDE.md` dosyasını, sonra `docs/plan/00-ortak.md` ve kendi kol dosyanı oku. `main`'e doğrudan push edilir: önce testleri çalıştır. Her push canlıya dağıtılır (`docs/deploy/canli-ortam.md`).
