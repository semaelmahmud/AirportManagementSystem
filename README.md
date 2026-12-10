# Airport Management System

Üniversite projesi — havalimanı operasyonlarının **simülasyonu**. Gerçek havalimanı altyapısına bağlı değildir.

## Mimari

```
Desktop (WPF + DevExpress) ──┐
                             ├── HTTPS / REST ──► API ──► Application ──► Core
Web (MVC + DevExtreme) ──────┘                     │                       ▲
                                                   └──► Infrastructure ────┘
                                                              │
                                                     SQL Server 2025 (AirportManagementDB)
```

| Proje | Görev | Referans verdiği projeler |
|---|---|---|
| AirportManagement.Core | Entity, DTO, arayüz, sabitler | — (bağımsız) |
| AirportManagement.Application | İş kuralları, servisler, doğrulama | Core |
| AirportManagement.Infrastructure | EF Core, SQL Server, Identity | Core, Application |
| AirportManagement.API | REST API, Swagger, JWT | Application, Infrastructure |
| AirportManagement.Web | ASP.NET Core MVC + DevExtreme | Core |
| AirportManagement.Desktop | WPF + DevExpress + MVVM | Core |
| AirportManagement.Tests | xUnit testleri | Core, Application, Infrastructure, API |

**Kural:** Web ve Desktop veritabanına doğrudan bağlanamaz; yalnızca API üzerinden konuşur.

## Gereksinimler
- Visual Studio 2026, .NET 10 SDK (global.json ile sabitlenmiştir)
- SQL Server 2025 (LocalDB: `(localdb)\MSSQLLocalDB`)
- DevExpress 26.1.7 ve geçerli DevExpress lisans anahtarı

## Paket sürümleri
Tüm NuGet sürümleri tek yerde: `Directory.Packages.props` (Central Package Management).

## Adresler (geliştirme)
- API + Swagger: https://localhost:7001/swagger
- Web: https://localhost:7002
