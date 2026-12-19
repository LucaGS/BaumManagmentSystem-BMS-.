# Baum-Management-System

Software für Baumkontrolleure: Bäume der Kunden verwalten, Kontrollen dokumentieren und Auswertungen erstellen.

Dieses Monorepo enthält vier eigenständige Dienste. Jeder Ordner wird auf Railway als eigener Service mit eigenem Root-Verzeichnis gebaut.

| Ordner | Dienst | Technik | Railway Root-Verzeichnis | Watch Path |
|---|---|---|---|---|
| [`frontend/`](frontend/) | Web-App | React 19, Vite 6, TypeScript (in `frontend/vite-react-template-main/`) | `/frontend` | `/frontend/**` |
| [`backend/`](backend/) | REST-API | ASP.NET Core 8, EF Core, PostgreSQL | `/backend` | `/backend/**` |
| [`ai-service/`](ai-service/) | KI-Befunde aus Foto und Sprache | Python 3.13, FastAPI, Google Gemini | `/ai-service` | `/ai-service/**` |
| [`admin-dashboard/`](admin-dashboard/) | Admin-Dashboard (Betrieb und Monetarisierung) | React 19, Vite 6, TypeScript | `/admin-dashboard` | `/admin-dashboard/**` |

Der Rest dieser Datei beschreibt die technische Architektur und wie die Abläufe von Ende zu Ende funktionieren. Alle Angaben stammen aus dem Code (Stand `main`, Dezember 2026) und aus der Railway-Konfiguration des Projekts **BMS**.

## Inhalt

1. [Überblick](#1-überblick)
2. [Komponenten](#2-komponenten)
3. [Kommunikationswege und Netz](#3-kommunikationswege-und-netz)
4. [Authentifizierung und Mandantentrennung](#4-authentifizierung-und-mandantentrennung)
5. [Datenmodell](#5-datenmodell)
6. [Abläufe von Ende zu Ende](#6-abläufe-von-ende-zu-ende)
7. [API-Übersicht](#7-api-übersicht)
8. [Deployment auf Railway](#8-deployment-auf-railway)
9. [Lokale Entwicklung](#9-lokale-entwicklung)
10. [Tests](#10-tests)
11. [Bekannte Eigenheiten und offene Punkte](#11-bekannte-eigenheiten-und-offene-punkte)
12. [Herkunft des Monorepos](#12-herkunft-des-monorepos)

---

## 1. Überblick

```mermaid
flowchart LR
    subgraph Nutzer
        K["Baumkontrolleur<br/>Browser / Handy"]
        C["Kunde<br/>Browser, ohne Login"]
        A["Admin<br/>Browser"]
    end

    subgraph Railway["Railway-Projekt BMS (Region europe-west4)"]
        FE["Frontend<br/>BMS-Frontnend-React-<br/>vite preview"]
        AD["admin-dashboard<br/>vite preview"]
        BE["Backend<br/>BMS BACKEND<br/>ASP.NET Core 8"]
        AI["ai-service<br/>FastAPI<br/>(keine öffentliche Domain)"]
        DB[("Postgres 17<br/>Volume")]
    end

    G[Google Gemini API]
    OSM["OpenStreetMap-Kacheln<br/>unpkg.com Leaflet"]
    MAIL["Mailprogramm<br/>des Nutzers"]

    K -- "HTTPS: HTML/JS laden" --> FE
    C -- "HTTPS: /freigabe/:token" --> FE
    K -- "HTTPS + JWT: /api/..." --> BE
    C -- "HTTPS ohne Login: /api/Public/Share/..." --> BE
    A -- "HTTPS: HTML/JS laden" --> AD
    A -- "HTTPS + JWT mit Rolle Admin: /api/Admin/..." --> BE
    BE -- "privates Netz<br/>X-Internal-Token" --> AI
    BE -- "Npgsql / EF Core" --> DB
    AI -- "HTTPS + API-Key" --> G
    K -. "Karten" .-> OSM
    K -. "mailto:" .-> MAIL
```

Das Frontend ist eine reine Single-Page-App. Der Frontend-Dienst liefert nur die gebauten Dateien aus; **alle Datenzugriffe gehen direkt vom Browser zum Backend**. Das Backend ist der einzige Dienst mit Zugriff auf die Datenbank und der einzige, der den KI-Dienst aufrufen darf.

## 2. Komponenten

### 2.1 Frontend (`frontend/vite-react-template-main/`)

| Thema | Umsetzung |
|---|---|
| Framework | React 19, React Router 7, TypeScript 5.7, Vite 6 |
| UI | Bootstrap 5 plus eigene Styles (`src/styles/apple-theme.css`, `mobile-first.css`, `consistency.css`), mobil zuerst mit Bottom-Navigation |
| Struktur | Feature-Ordner nach Fachthema: `src/features/<thema>/{components,pages,forms,utils,hooks}`, gemeinsame Bausteine in `src/shared/`, Datentypen und Mapper in `src/entities/`, Layout in `src/widgets/` |
| Seiten | Lazy geladen über `React.lazy` in `src/app/App.tsx` |
| API-Adresse | Build-Variable `VITE_API_BASE_URL` (`src/shared/config/appConfig.ts`). Ohne Variable: `npm run dev` nutzt `http://localhost:5290`, ein Production-Build das Production-Backend |
| HTTP | `authFetch` in `src/shared/lib/auth.ts`: hängt das JWT an, löscht es bei 401/403 |
| Karten | Leaflet 1.9.4 wird zur Laufzeit von unpkg.com nachgeladen (`src/shared/maps/leafletUtils.ts`), Kacheln von OpenStreetMap |
| PDF | `@react-pdf/renderer`, im Browser erzeugt, lazy geladen |
| Sprache | Deutsch und Englisch (`src/shared/i18n/`); Kundendokumente (PDF, Erinnerungsmail) sind immer Deutsch |
| Lokaler Zustand | `localStorage`: `token` (JWT), `bms-settings` (Sprache, Darstellung), `bms-tutorial` (Stand der Einführungstour), `bms-whats-new` (schon gezeigte Neuigkeiten) |
| Neuigkeiten nach Deploy | Popup „Neu in BMS“ beim ersten Öffnen nach einem Deploy mit neuen Funktionen. Neue Funktion = neuer Eintrag oben in `src/features/whats-new/releases.ts` plus englischer Text in `src/shared/i18n/en-whats-new.ts`. Deploys ohne neuen Eintrag zeigen kein Popup |

Routen (aus `src/app/App.tsx`):

| Pfad | Login nötig | Inhalt |
|---|---|---|
| `/` | nein | Start (ausgeloggt: Landingpage, eingeloggt: „Heute“-Übersicht mit fälligen Bäumen) |
| `/login`, `/signup` | nein | Anmeldung, Registrierung |
| `/about`, `/imprint`, `/privacy`, `/settings` | nein | Info-Seiten, Einstellungen |
| `/green-areas` | ja | Liste der Grünflächen |
| `/green-areas/:greenAreaId/:greenAreaName` | ja | Grünfläche mit Baumliste, Karte, Export, Kunden-Link, Erinnerungsmail |
| `/trees` | ja | Alle Bäume, inkl. „jetzt fällig“ und „in meiner Nähe“ |
| `/trees/:treeId` | ja | Baum mit Fotos und Kontrollverlauf |
| `/trees/:treeId/inspection` | ja | Kontrolle erfassen (eigene Seite, mehrstufig) |
| `/inspections`, `/inspections/:id`, `/inspections/:id/edit` | ja | Kontrollen listen, ansehen, am selben Tag korrigieren |
| `/freigabe/:token` | nein | Öffentliche Kundenansicht einer Grünfläche, eigenes Layout ohne App-Rahmen |

### 2.2 Backend (`backend/`)

| Thema | Umsetzung |
|---|---|
| Framework | ASP.NET Core 8, Controller-basiert (`Controllers/`) |
| Schichten | Controller → Service (`Services/`, per DI als `Scoped`) → `AppDbContext` (EF Core) |
| Datenbank | Production/Demo: PostgreSQL über Npgsql. Development: EF-Core-InMemory-Datenbank (`BmsDevelopmentDb`) |
| Migrationen | `Migrations/`, werden beim Start mit `db.Database.Migrate()` angewendet (nur außerhalb von Development) |
| Auth | JWT Bearer, HS512, Passwort-Hashing mit `PasswordHasher<User>` aus ASP.NET Identity |
| CORS | Erlaubte Origins aus `CORS_ALLOWED_ORIGINS` (Semikolon-getrennt), sonst aus `appsettings.json` (`Cors:AllowedOrigins`) |
| Rate Limits | `public-share`: 300 Anfragen/Minute pro Client-IP (aus `X-Forwarded-For`). `inspection-suggestions`: 10 Anfragen/Minute pro Nutzer |
| KI-Anbindung | `Services/InspectionAiClient.cs`, typisierter `HttpClient` mit 90 s Timeout |
| API-Doku | Nur in Development: OpenAPI unter `/openapi/v1.json`, Scalar-UI unter `/scalar/v1` |
| Port | 8080 (`ASPNETCORE_URLS=http://+:8080` im Dockerfile) |

Middleware-Reihenfolge in `Program.cs`: `UseRouting` → Logging von 405-Antworten → `UseCors` → `UseAuthentication` → `UseAuthorization` → `UseRateLimiter` → `MapControllers`.

### 2.3 KI-Dienst (`ai-service/`)

| Thema | Umsetzung |
|---|---|
| Framework | FastAPI auf Uvicorn, lauscht auf `::` (IPv4 und IPv6, nötig für Railways privates Netz) |
| Modell | Google Gemini über `google-genai`, API-Version `v1beta`, Standard `gemini-flash-latest` |
| Endpunkte | `GET /health`, `POST /analyze` (multipart) |
| Schutz | Header `X-Internal-Token` muss `AI_SERVICE_TOKEN` entsprechen (Vergleich mit `hmac.compare_digest`) |
| Ausgabe | Structured Output nach Pydantic-Schema (`RawSuggestion`), danach Bereinigung gegen den Befundkatalog (`sanitize.py`, `catalog.py`) |
| Ausfallsicherheit | Bei 5xx bis zu 3 Versuche mit Backoff (1,5 s, 3 s); bei Überlast einmal ein anderes Flash-Modell; bei unbekanntem Modell (404) automatisch das neueste stabile Flash-Modell |

Details zu Feldern und Fehlercodes: [ai-service/README.md](ai-service/README.md).

### 2.4 PostgreSQL

Railway-Template `postgres-ssl:17` mit Volume unter `/var/lib/postgresql/data`. Das Backend verbindet sich über die Variablen `PGHOST`, `PGPORT`, `PGDATABASE`, `PGUSER`, `POSTGRES_PASSWORD` (Verbindung mit `Trust Server Certificate=true`). Bilder liegen als `bytea` direkt in der Tabelle `Images`, es gibt keinen separaten Dateispeicher.

### 2.5 Admin-Dashboard (`admin-dashboard/`)

| Thema | Umsetzung |
|---|---|
| Framework | React 19, React Router 7, TypeScript 5.7, Vite 6, eigenes schlankes CSS (gleiche Farben wie die App, hell und dunkel) |
| Login | Gleicher Login wie die App (`POST /api/Auth/Login`). Zugang nur mit Rolle `Admin`: Das Dashboard prüft den `role`-Claim und danach `GET /api/Admin/Me` |
| Token | Nur in `sessionStorage` (`bms-admin-token`), verschwindet mit dem Tab. Bei 401 meldet das Dashboard ab |
| Guard | `src/auth/RequireAdmin.tsx` lässt nur gültige, nicht abgelaufene Admin-Tokens durch |
| Seiten | Übersicht, Nutzer (Abo, Grenzen, Rolle, Sperre), Kunden-Links, KI-Nutzung, Tarife, Rechnungen, Feature-Flags, Ankündigungen, Systemstatus mit Einstellungen, Audit-Log |
| API-Adresse | `VITE_API_BASE_URL`, Rückfall wie im Frontend |
| Auslieferung | `vite preview` mit Sicherheits-Headern (`X-Frame-Options: DENY`, `noindex`, `no-referrer`). Erlaubte Hosts: `*.up.railway.app` und `ADMIN_ALLOWED_HOSTS` |

## 3. Kommunikationswege und Netz

| Von → Nach | Weg | Schutz |
|---|---|---|
| Browser → Frontend | Öffentlich, HTTPS über die Railway-Domain | keiner nötig (statische Dateien) |
| Browser → Backend | Öffentlich, HTTPS über die Railway-Domain des Backends | JWT im `Authorization`-Header, CORS auf die Frontend-Domains beschränkt |
| Admin-Browser → Backend | Öffentlich, HTTPS | JWT mit Rolle `Admin`, Rolle wird zusätzlich in der Datenbank geprüft; Admin-Domain per `CORS_ALLOWED_ORIGINS` |
| Kunde → Backend (Kunden-Link) | Öffentlich, HTTPS | Geheimer Token in der URL, Rate Limit, immer 404 bei ungültigem Token |
| Backend → ai-service | **Privates Railway-Netz** (`*.railway.internal`, IPv6), HTTP | `X-Internal-Token`; der Dienst hat keine öffentliche Domain |
| Backend → Postgres | Railway-Verbindung über die PG-Variablen | Passwort |
| ai-service → Gemini | Öffentlich, HTTPS | `GEMINI_API_KEY` |
| Browser → OpenStreetMap / unpkg | Öffentlich, HTTPS | – |

TLS endet am Railway-Edge-Proxy. Darum liest das Rate-Limit die echte Client-IP aus `X-Forwarded-For`.

Warum das Frontend nicht über das private Netz mit dem Backend spricht: Die Anfragen kommen aus dem Browser des Nutzers, nicht aus dem Frontend-Container. Der Browser kann `*.railway.internal` nicht erreichen, deshalb braucht das Backend eine öffentliche Domain.

## 4. Authentifizierung und Mandantentrennung

### 4.1 Registrierung und Login

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant API as Backend (AuthController)
    participant S as AuthService
    participant DB as Postgres

    B->>API: POST /api/Auth/Register {username, password, email}
    API->>S: RegisterAsync
    S->>DB: Username schon vorhanden?
    S->>DB: INSERT User (Passwort gehasht mit PasswordHasher)
    API-->>B: 200 User

    B->>API: POST /api/Auth/Login {username, password}
    API->>S: LoginAsync
    S->>DB: User per Username laden, Hash prüfen
    S-->>API: JWT (HS512, 30 Tage gültig)
    API-->>B: token
    B->>B: localStorage["token"] = JWT, Event app-auth-token-changed
```

Inhalt des Tokens (`AuthService.CreateToken`): `sub` und `nameidentifier` = User-ID, `unique_name` = Benutzername, `email`, `jti` und `role` (`User` oder `Admin`). Issuer `BMS-Backend`, Audience `BMS-Backend-Users` (aus `appsettings.json`). Das Backend prüft Issuer, Audience, Laufzeit und Signatur.

### 4.2 Signaturschlüssel

`Services/JwtSigningKey.cs` liest den Schlüssel nur aus der Umgebung: zuerst `AppSettings__Token`, dann den alten Namen `JWT_SECRET_KEY`. Er muss mindestens 64 Bytes lang sein. Außerhalb von Development startet das Backend ohne gültigen Schlüssel nicht. In Development wird ohne Schlüssel pro Start ein Zufallsschlüssel erzeugt. Die Rotation auf Railway ist in [backend/README.md](backend/README.md#schluessel-auf-railway-rotieren) beschrieben.

### 4.3 Jede Anfrage

1. `authFetch` setzt `Authorization: bearer <token>`.
2. Die JWT-Middleware validiert das Token. Controller mit `[Authorize]` lehnen ungültige Tokens mit 401 ab.
3. `CurrentUserService` liest die User-ID aus den Claims (`nameidentifier`, `sub`, `userid` oder `Id`).
4. Jeder Service filtert **jede** Abfrage auf `UserId == aktueller Nutzer`. Fremde IDs liefern 404, nicht 403.
5. Antwortet das Backend mit 401 oder 403, löscht das Frontend das Token. Die App wechselt in den ausgeloggten Zustand, und der Bild-Cache im Speicher wird geleert.

Die Trennung zwischen Kontrolleuren liegt also vollständig in den Services. Daran ändern die Rollen nichts: Auch ein Admin sieht in den normalen Endpunkten nur seine eigenen Daten. Fremde Daten gibt es nur unter `/api/Admin/...`. Datenbank-Policies gibt es nicht.

Gesperrte Nutzer (`User.IsSuspended`) weist die JWT-Middleware sofort mit 401 ab, auch mit noch gültigem Token. Der Login liefert für sie „Wrong credentials“.

### 4.4 Rollen und Admin-Zugang

```mermaid
sequenceDiagram
    autonumber
    participant AD as admin-dashboard
    participant API as Backend
    participant C as UserAccessCache (30 s)
    participant DB as Postgres

    AD->>API: POST /api/Auth/Login
    API-->>AD: JWT mit role=Admin
    AD->>AD: role-Claim prüfen, sonst abweisen
    AD->>API: GET /api/Admin/Me
    API->>API: Policy AdminOnly: RequireRole("Admin")
    API->>C: Ist die Nutzer-ID noch Admin und nicht gesperrt?
    C->>DB: nur bei leerem Cache
    API-->>AD: 200, sonst 403
```

- **Rollen:** `User` (Standard) und `Admin`, Spalte `Users.Role`. Die Migration gibt allen bestehenden Konten `User`.
- **Policy `AdminOnly`** (`Services/Admin/AdminAccess.cs`) schützt alle Controller unter `/api/Admin/...`: `role`-Claim `Admin` **und** aktuelle Rolle in der Datenbank. Ohne Token gibt es 401, mit Nutzer-Token 403. Ein Rollenentzug wirkt damit nach spätestens 30 Sekunden, obwohl ein Token 30 Tage gilt.
- **Keine Selbst-Beförderung:** `UserDto` hat kein Rollenfeld, und `AuthService.RegisterAsync` setzt immer `User`. Ein Test schickt bewusst `"role":"Admin"` mit.
- **Erster Admin:** Railway-Variable `ADMIN_BOOTSTRAP_USERNAMES` (kommagetrennte Benutzernamen). Beim Start macht das Backend **bestehende** Konten mit diesen Namen zu Admins und schreibt das ins Audit-Log. Es legt nie selbst ein Konto an und kennt kein Passwort. Danach die Variable wieder entfernen, sonst würde ein später registriertes Konto mit diesem Namen beim nächsten Start ebenfalls Admin.
- **Weitere Admins** vergibt ein Admin im Dashboard (Nutzer → Zum Admin machen). Sich selbst kann ein Admin weder die Rolle entziehen noch sperren.
- **Audit-Log:** Jede schreibende Admin-Aktion landet in `AdminAuditLogs` mit Zeitpunkt, Admin-ID, Admin-Name, Aktion, Ziel, Details und IP.

### 4.5 Konto anfragen statt registrieren

- **Selbst registrieren ist aus.** `POST /api/Auth/Register` antwortet mit 403, solange die Einstellung `auth.selfSignupEnabled` im Admin-Dashboard (Systemstatus → Einstellungen) aus ist. Die App zeigt unter `/signup` und `/request-access` dann das Formular „Konto anfragen“.
- **Ablauf:** Anfrage landet in `AccountRequests` → Admin-Dashboard „Kontoanfragen“ (mit Zähler in der Navigation und auf der Übersicht) → „Konto anlegen“ erzeugt Benutzernamen und ein zufälliges Startpasswort, optional mit Tarif und Testphase → Passwort wird nur einmal angezeigt und per `mailto:` aus dem eigenen Mailprogramm verschickt. Das Backend verschickt selbst keine Mails.
- **Ohne Anfrage:** Nutzer → „Konto anlegen“. Bei vergessenem Passwort: Nutzer → „Neues Passwort erzeugen“.
- **Passwort ändern** kann jeder Nutzer selbst unter Einstellungen → Konto.
- Bestehende Konten und Logins ändern sich nicht. Admins entstehen weiter nur über „Zum Admin machen“ oder `ADMIN_BOOTSTRAP_USERNAMES`.

### 4.6 Demo-Konto

- **Ein gemeinsames Konto** (`Users.IsDemo = true`, Benutzername `demo`) für alle Besucher. Anmelden nur über „Demo ausprobieren“ (`POST /api/Auth/Demo`), nie mit Passwort. Das Token trägt den Claim `demo=true` und gilt 24 Stunden.
- **Beispieldaten** (`Services/DemoSeedData.cs`): 3 Grünflächen mit Ansprechpartner, 13 Bäume, 12 Kontrollen mit typischen Befunden und Maßnahmen, relativ zum Zeitpunkt des Zurücksetzens. Es gibt also immer fällige, überfällige und frisch kontrollierte Bäume.
- **Zurücksetzen:** `DemoResetBackgroundService` prüft alle 10 Minuten (erstmals 30 s nach dem Start), ob `demo.resetHours` (Standard 24) um sind. Dann löscht `DemoAccountService` alles mit der `UserId` des Demo-Kontos und spielt die Beispieldaten neu ein, in einer Transaktion. Konten ohne `IsDemo` oder mit Rolle Admin werden nie angefasst. Im Dashboard unter Systemstatus → Demo-Konto lässt es sich auch sofort zurücksetzen.
- **Grenzen:** keine Kontoverwaltung (kein Passwort, kein Admin, kein Passwort-Reset), höchstens `demo.maxAiRequestsPerDay` (Standard 20) KI-Auswertungen in 24 Stunden für alle Besucher zusammen. Kennzahlen auf der Dashboard-Übersicht zählen das Demo-Konto nicht mit.
- **Abschalten:** Einstellung `demo.enabled` auf aus. Gehört der Name `demo` schon einem echten Konto, wird kein Demo-Konto angelegt und das Dashboard zeigt den Grund.
- Nicht zu verwechseln mit der Railway-Umgebung „Demo“ (Abschnitt 8): Das Demo-Konto liegt in der normalen Production-Datenbank.

## 5. Datenmodell

```mermaid
erDiagram
    User ||--o{ GreenArea : "UserId"
    User ||--o{ Tree : "UserId"
    User ||--o{ Inspection : "UserId"
    User ||--o{ ArboriculturalMeasure : "UserId (Katalog)"
    GreenArea ||--o{ Tree : "GreenAreaId"
    GreenArea ||--o{ GreenAreaShareLink : "GreenAreaId"
    Tree ||--o{ Inspection : "TreeId"
    Tree ||--o{ Image : "TreeId"
    Tree |o--o| Inspection : "LastInspectionId"
    Inspection ||--|| CrownInspection : "InspectionId"
    Inspection ||--|| TrunkInspection : "InspectionId"
    Inspection ||--|| StemBaseInspection : "InspectionId"
    Inspection }o--o{ ArboriculturalMeasure : "n:m"

    User {
        int Id PK
        string Username
        string HashedPassword
        string Email
        string Role "User oder Admin"
        datetime CreatedAt "optional"
        datetime LastLoginAt "optional"
        bool IsSuspended
    }
    GreenArea {
        int Id PK
        int UserId
        string Name
        double Latitude
        double Longitude
        string ContactName "optional"
        string ContactEmail "optional"
    }
    Tree {
        int Id PK
        int UserId
        int GreenAreaId
        int Number "eindeutig je UserId"
        string Species
        double Latitude
        double Longitude
        double TreeSizeMeters
        double CrownDiameterMeters
        string CrownShape
        string TrafficSafetyExpectation
        int NumberOfTrunks
        double TrunkDiameter1_2_3
        int LastInspectionId "optional"
        datetime NextInspection
    }
    Inspection {
        int Id PK
        int TreeId
        int UserId
        datetime PerformedAt "UTC, vom Server gesetzt"
        bool IsSafeForTraffic
        string Vitality
        string DevelopmentalStage
        string Description
        string MeasureDeadline
        int NewInspectionIntervall "Monate"
    }
    CrownInspection {
        int Id PK
        int InspectionId
        string Notes
        bool Befunde_51 "je mit ...Description"
    }
    TrunkInspection {
        int Id PK
        int InspectionId
        string Notes
        bool Befunde_42 "je mit ...Description"
    }
    StemBaseInspection {
        int Id PK
        int InspectionId
        string Notes
        bool Befunde_24 "je mit ...Description"
    }
    ArboriculturalMeasure {
        int Id PK
        int UserId
        string MeasureName
        string Description
    }
    Image {
        int Id PK
        int TreeId
        string FileName
        string ContentType
        bytes Data
    }
    GreenAreaShareLink {
        int Id PK
        int GreenAreaId
        int UserId
        string Token "eindeutig"
        datetime CreatedAt
        datetime ExpiresAt "optional"
        datetime RevokedAt "optional"
        datetime LastAccessedAt
        int AccessCount
    }
```

Wichtige Regeln im Modell:

- **Befunde als feste Spalten.** Jeder Befund (z. B. `Deadwood`, `FungalFruitingBody`) ist ein `bool` mit passendem `...Description`-Text in der jeweiligen Teilkontrolle für Krone, Stamm oder Stammfuß. Der Katalog des KI-Dienstes (`ai-service/app/catalog.py`) spiegelt genau diese Felder. Ein Test vergleicht beide und schlägt fehl, sobald sie auseinanderlaufen.
- **Kaum Fremdschlüssel.** `Tree`, `Image`, `Inspection` und `GreenAreaShareLink` hängen nur über Id-Spalten zusammen. Fremdschlüssel gibt es nur zwischen Kontrolle und Teilkontrollen sowie für die n:m-Tabelle zu den Maßnahmen. Das Löschen räumt deshalb im Service auf:
  - Baum löschen (`TreeService.DeleteTreeAsync`) entfernt seine Kontrollen samt Teilkontrollen und seine Bilder.
  - Grünfläche löschen (`GreenAreaService.DeleteGreenAreaAsync`) entfernt ihre Bäume, deren Kontrollen und Bilder sowie alle Kunden-Links.
- **Baumnummer** ist pro Nutzer eindeutig (Unique-Index auf `UserId, Number`).
- **Nächste Kontrolle** (`Tree.NextInspection`) wird beim Speichern einer Kontrolle auf „jetzt + Intervall in Monaten“ gesetzt. Nie kontrollierte Bäume haben `DateTime.MinValue`.
- **Maßnahmen** (`ArboriculturalMeasure`) sind ein eigener Katalog je Nutzer und werden Kontrollen n:m zugeordnet.
- **Admin-Tabellen** (`Entities/Admin/AdminEntities.cs`), alle nur über `/api/Admin/...` erreichbar: `Plans` (Tarife mit Preisen und Grenzen, beim ersten Start mit Free, Pro und Business befüllt), `UserSubscriptions` (höchstens ein Abo je Nutzer, mit Rabatt und eigenen Grenzen), `Invoices`, `FeatureFlags`, `Announcements`, `AiUsageEvents` (jeder KI-Aufruf mit Dauer und Erfolg), `AdminAuditLogs` und `SystemSettings`.
- **Grenzen werden noch nicht durchgesetzt.** Das Dashboard zeigt Nutzung gegen Grenze und markiert Überschreitungen. Die App kann Tarif, Grenzen und Flags über `GET /api/Features` lesen; das Sperren beim Überschreiten ist ein eigener nächster Schritt.

## 6. Abläufe von Ende zu Ende

### 6.1 Grünfläche anlegen

1. Der Nutzer füllt in `/green-areas` das Formular aus (`GreenAreaForm.tsx`): Name, Position (Karte oder GPS) und optional einen Ansprechpartner mit Name und E-Mail.
2. `POST /api/GreenAreas/Create` mit JSON. `GreenAreaService` setzt `UserId` aus dem Token und speichert leere Kontaktfelder als `null`.
3. Ändern mit `PUT /api/GreenAreas/{id}`, löschen mit `DELETE /api/GreenAreas/{id}` (löscht alles darunter mit, siehe oben).

### 6.2 Baum anlegen

```mermaid
sequenceDiagram
    autonumber
    participant U as Kontrolleur
    participant FE as TreeForm.tsx
    participant API as Backend
    participant DB as Postgres

    FE->>API: GET /api/Trees/GetLastCreatedTree
    API-->>FE: letzter Baum
    FE->>FE: Nummer +1 vorschlagen, Werte übernehmen
    U->>FE: Position per GPS (watchPosition) oder Karte, Art, Maße
    FE->>API: POST /api/Trees/Create
    API->>DB: Nummer für diesen Nutzer schon vergeben?
    alt Nummer frei
        API->>DB: INSERT Tree
        API-->>FE: 200 Tree
    else Nummer vergeben
        API-->>FE: 400 "A tree with this number already exists."
    end
```

Die Position kommt aus `navigator.geolocation` (`TreeLocationPicker.tsx` beobachtet die Genauigkeit fortlaufend) oder aus einem Klick in die Leaflet-Karte.

### 6.3 Kontrolle erfassen

Die Kontrolle hat eine eigene Seite (`/trees/:treeId/inspection`, `InspectionFormPage.tsx`) mit mehreren Schritten: Grunddaten (Vitalität, Entwicklungsphase, Verkehrssicherheit), Befunde für Krone, Stamm und Stammfuß, danach Maßnahmen, Frist und Intervall.

```mermaid
sequenceDiagram
    autonumber
    participant FE as InspectionForm
    participant API as InspectionsController
    participant S as InspectionService
    participant DB as Postgres

    FE->>API: GET /api/ArboriculturalMeasures/GetAll
    FE->>API: GET /api/Inspections/ByTreeId/{treeId} (Vorbelegung aus letzter Kontrolle)
    opt neue Maßnahme
        FE->>API: POST /api/ArboriculturalMeasures/Create
    end
    FE->>API: POST /api/Inspections/Create (inkl. crown/trunk/stemBase, measureIds)
    API->>S: CreateInspectionAsync
    S->>DB: Baum gehört Nutzer? Maßnahmen gehören Nutzer?
    S->>DB: BEGIN
    S->>DB: INSERT Inspection (PerformedAt = Serverzeit UTC)
    S->>DB: INSERT Crown/Trunk/StemBaseInspection
    S->>DB: UPDATE Tree: LastInspectionId, NextInspection = jetzt + Intervall
    S->>DB: COMMIT
    API-->>FE: Kontrolle
    FE->>FE: Nächsten fälligen Baum vorschlagen (findNextDueTree)
```

- **Korrektur nur am selben Tag.** `PUT` und `DELETE /api/Inspections/{id}` sind nur am Kalendertag der Erstellung erlaubt (Zeitzone Europe/Berlin, `InspectionService.IsEditableToday`). Danach gilt die Kontrolle als Protokoll.
- **Löschen** setzt `LastInspectionId` und `NextInspection` des Baums auf die vorherige Kontrolle zurück.
- **Kontrollrunde.** Nach dem Speichern schlägt `findNextDueTree` den nächsten fälligen Baum vor, damit der Kontrolleur draußen durchgehen kann.
- **Fälligkeit.** `dueTrees.ts` sortiert nach Dringlichkeit: überfällig, nie kontrolliert, fällig in den nächsten 30 Tagen, später.

### 6.4 KI-Auswertung per Foto und Diktat

```mermaid
sequenceDiagram
    autonumber
    participant U as Kontrolleur
    participant FE as AiAssistPanel
    participant API as InspectionSuggestionsController
    participant AI as ai-service
    participant G as Gemini

    FE->>API: GET /api/InspectionSuggestions/Status
    API-->>FE: {available: AI_SERVICE_URL gesetzt?}
    U->>FE: bis 4 Fotos, Diktat (Web Speech API im Browser)
    FE->>FE: Fotos auf max. 1600 px / JPEG 0,82 verkleinern
    FE->>API: POST /api/InspectionSuggestions/Analyze (multipart: Transcript, TreeId, Images)
    API->>API: Rate Limit 10/min, Größe, Typ, Länge prüfen
    API->>API: Baum laden → Kurzbeschreibung (Art, Höhe, Durchmesser)
    API->>AI: POST /analyze + X-Internal-Token (privates Netz)
    AI->>G: generate_content (Fotos + Prompt + JSON-Schema)
    G-->>AI: RawSuggestion (JSON)
    AI->>AI: sanitize: nur Katalog-Befunde, gültige Werte
    AI-->>API: {suggestion, hints, discardedFindings}
    API-->>FE: unverändert durchgereicht
    FE->>FE: applySuggestion: Formular vorbelegen
    U->>FE: prüfen, ändern, speichern (normaler Ablauf 6.3)
```

- Die **Spracherkennung** läuft im Browser über `SpeechRecognition` bzw. `webkitSpeechRecognition`. Zum Server geht nur der fertige Text.
- Die KI **speichert nichts**. Sie liefert einen Vorschlag, gespeichert wird erst mit dem normalen Formular.
- `null`-Felder im Vorschlag heißen „nicht beurteilt“, dort bleibt das Formularfeld unverändert. `isSafeForTraffic` setzt die KI nur, wenn der Kontrolleur es ausdrücklich diktiert.
- Fehler kommen als `{"detail": "..."}` mit deutschem Text. Das Backend übersetzt Netzwerkfehler und ein falsches internes Token in 503, eine Antwort ohne JSON in 502.

### 6.5 Fotos hochladen und Bild-Caching

```mermaid
sequenceDiagram
    autonumber
    participant FE as TreeImageUploader
    participant C as treeImageCache (Speicher)
    participant HC as HTTP-Cache des Browsers
    participant API as ImagesController
    participant DB as Postgres

    Note over FE: Upload
    FE->>FE: max. 30 MB Eingabe, auf 1600 px verkleinern,<br/>JPEG-Qualität 0,82 → bis 0,48 bis unter 800 KB
    FE->>API: POST /api/Images/CreateImage (JSON, Data als Base64)
    API->>DB: Baum gehört Nutzer? INSERT Image
    API-->>FE: Metadaten {id, contentUrl}
    FE->>C: primeTreeImageCache (Blob direkt merken)

    Note over FE: Anzeigen
    FE->>API: GET /api/Images/GetImages/{treeId}
    API->>DB: nur Metadaten (ohne Data-Spalte)
    API-->>FE: [{id, contentUrl: api/Images/{id}/content, sizeBytes}]
    FE->>C: getCachedTreeImageUrl(contentUrl)
    alt schon in dieser Sitzung geladen
        C-->>FE: Object-URL
    else
        C->>HC: authFetch(contentUrl)
        alt im HTTP-Cache
            HC-->>C: Bild (oder 304 per ETag)
        else
            HC->>API: GET /api/Images/{id}/content
            API->>DB: SELECT Image
            API-->>HC: Bild, Cache-Control private max-age=1 Jahr immutable, ETag "img-{id}"
        end
        C-->>FE: Object-URL (max. 120 Bilder, LRU)
    end
```

Die Bild-ID ist unveränderlich: `PUT /api/Images/{id}` legt ein **neues** Bild mit neuer ID an und löscht das alte. Dadurch darf der Browser jede ID dauerhaft cachen. Bei `If-None-Match` prüft das Backend nur, ob das Bild existiert und dem Nutzer gehört, und antwortet mit 304, ohne die Bilddaten zu lesen. Beim Logout leert das Frontend den Speicher-Cache.

### 6.6 PDF-Export und Druck

Alle Berichte entstehen **im Browser**, das Backend liefert nur Daten. `@react-pdf/renderer` wird erst beim Klick nachgeladen.

| Export | Wo | Wie |
|---|---|---|
| Kontrollprotokoll (PDF) | Kontrolle ansehen (`InspectionDetails.tsx`) | `InspectionPdfDocument.tsx`, mit Maßnahmen aus `/api/ArboriculturalMeasures/GetAll` und einer schematischen Karte als PNG (`buildMapPreviewDataUrl`) |
| Grünflächenbericht (PDF) | Grünfläche → Aktionen (`GreenAreaDetails.tsx`) | `GreenAreaDataPdfDocument.tsx`: alle Bäume mit letzter Kontrolle und Maßnahmen, Daten über `GetByGreenAreaId`, `ByTreeId` und `GetAll` gesammelt |
| Kartendruck | Grünfläche → Aktionen | HTML-Druckansicht (`GreenAreaMapPrint`) und `window.print()` |

Dateinamen kommen aus `src/shared/lib/exportNaming.ts`. Beispiele liegen im Projektordner `pdf-export/`.

### 6.7 Kunden-Link (öffentliche Ansicht einer Grünfläche)

```mermaid
sequenceDiagram
    autonumber
    participant K as Kontrolleur
    participant FE as ShareLinkDialog
    participant API as Backend
    participant DB as Postgres
    participant C as Kunde

    K->>FE: Kunden-Link erstellen (Gültigkeit in Tagen oder unbefristet)
    FE->>API: POST /api/ShareLinks/Create {greenAreaId, expiresInDays}
    API->>DB: Fläche gehört Nutzer? Token = 24 Zufallsbytes (Base64Url)
    API-->>FE: {token, expiresAt, ...}
    FE->>FE: Link .../freigabe/{token} kopieren oder navigator.share
    K-->>C: Link per Mail, Messenger ...

    C->>FE: /freigabe/{token} öffnen (ohne Login)
    FE->>API: GET /api/Public/Share/{token}
    API->>DB: Link aktiv? (nicht widerrufen, nicht abgelaufen)
    API->>DB: Fläche, Bäume, Kontrollen, Maßnahmen, Bild-IDs
    API->>DB: LastAccessedAt, AccessCount++
    API-->>FE: PublicGreenAreaDto (Cache-Control no-store, noindex)
    FE->>API: GET /api/Public/Share/{token}/Images/{imageId}
    API-->>FE: Bild, nur wenn es zu einem Baum dieser Fläche gehört
```

- Ungültige, abgelaufene und widerrufene Tokens liefern immer **404**. So lässt sich nicht erkennen, ob es einen Token je gab. Dazu kommt ein Rate Limit von 300 Anfragen pro Minute und IP.
- Die öffentliche Antwort enthält bewusst nur das, was der Kunde braucht: keine Nutzer-ID, keine Kontakt-Daten, keine Kontroll-IDs. Befunde werden per Reflection aus den `bool`-Feldern gesammelt (`ShareLinkService.CollectFindings`) und im Frontend mit `findingLabels.ts` beschriftet.
- Widerruf: `DELETE /api/ShareLinks/{id}` setzt `RevokedAt`. Die Liste der aktiven Links liefert `GET /api/ShareLinks/ByGreenArea/{id}`.

### 6.8 Erinnerungsmail an den Ansprechpartner

Die Erinnerungsmail läuft **ohne Mailserver**:

1. In der Grünfläche (nur mit hinterlegter Kontakt-E-Mail) öffnet `ReminderMailDialog.tsx`.
2. `selectTreesForReminder` wählt die Bäume aus, die überfällig sind, nie kontrolliert wurden oder in 30, 90 oder 180 Tagen fällig werden (wählbar).
3. `buildReminderMail` erzeugt Betreff und Text auf Deutsch, mit dem Benutzernamen aus dem JWT als Absender.
4. `buildMailtoUrl` baut einen `mailto:`-Link nach RFC 6068 (Zeilenumbrüche als CRLF). Der Klick öffnet das Mailprogramm des Nutzers, die Mail geht also von seiner eigenen Adresse. Bei sehr langen Links bietet der Dialog Kopieren an.

### 6.9 Hilfe-Chat und Einführungstour

Der Hilfe-Chat (`features/help/`) ist **komplett clientseitig**, es gibt dafür keinen Server und keine KI:

```mermaid
flowchart TD
    A[Hilfe-Button] --> B["Vorschläge passend zur Seite<br/>suggestHelpTopics(pathname)"]
    A --> C[Freitext-Frage]
    C --> D["searchHelpTopics:<br/>Wort-Treffer zählen, Score ≥ 2"]
    B --> E[Antwort aus HELP_TOPICS]
    D -->|Treffer| E
    D -->|kein Treffer| M["Mail an den Support<br/>mailto: über eigenes Mailprogramm"]
    E --> F{Hat es geholfen?}
    F -->|Nein| M
    E --> T["„Zeig es mir“:<br/>geführte Anleitung"]
    T --> W["Tutorial-Workflow<br/>green-area, tree, inspection, photo, report, due"]
```

Die geführten Anleitungen (`features/tutorial/`) bedienen die **echte Oberfläche**: Ein Regisseur (`director.ts`) bewegt einen sichtbaren Finger, tippt Felder an und setzt Werte über native Setter plus `input`- und `change`-Events. Dabei entstehen echte Beispieldaten über die normale API (Grünfläche, Baum, Kontrolle, Maßnahme, Beispielfoto). Am Ende löscht `cleanup.ts` sie wieder per `DELETE`. Den Fortschritt hält `localStorage` (`bms-tutorial`) fest, damit die Tour auch nach einem Neuladen weiterläuft.

### 6.10 Baum per Foto und Diktat anlegen

Gleicher Weg wie in 6.4, nur für das Formular „Baum anlegen“:

1. Im Baum-Formular nimmt der Kontrolleur bis zu 4 Fotos auf und diktiert Art und Maße (`features/trees/ai/`).
2. `POST /api/TreeSuggestions/Analyze` (multipart: `Transcript`, optional `GreenAreaId`, `Images`). Das Backend prüft Größe, Typ und Rate Limit wie in 6.4 und gibt den Namen der Grünfläche als Kontext mit.
3. Das Backend reicht die Anfrage über das private Netz an `POST /analyze-tree` des `ai-service` weiter.
4. Die Antwort (Art mit Sicherheit, Nummer, Höhe, Kronendurchmesser, Stämme, Stammdurchmesser, Verkehrssicherheitserwartung, jeweils mit „geschätzt“-Markierung) belegt das Formular vor. `treeAiSuggestion.ts` bereinigt die Werte.
5. Gespeichert wird weiter über `POST /api/Trees/Create`. Die Fotos werden nach dem Speichern als Baumfotos hochgeladen und stehen bei der ersten Kontrolle vorausgewählt zur Verfügung.

Jeder Aufruf (Kontrolle und Baum) wird in `AiUsageEvents` mitgeschrieben und erscheint im Admin-Dashboard unter KI-Nutzung.

## 7. API-Übersicht

Alle Pfade sind relativ zur Backend-Domain. 🔒 = JWT nötig.

| Methode | Pfad | | Zweck |
|---|---|---|---|
| GET | `/api/Auth/Options` | | Bietet die App Demo, Kontoanfrage oder Selbstregistrierung an? |
| POST | `/api/Auth/Register` | | Konto anlegen. Standardmäßig aus (403), Schalter im Admin-Dashboard |
| POST | `/api/Auth/RequestAccount` | | Konto anfragen (5 pro Stunde je IP, Honeypot-Feld `website`) |
| POST | `/api/Auth/Demo` | | JWT für das Demo-Konto, 24 Std gültig (20 pro 10 Min je IP) |
| POST | `/api/Auth/Login` | | JWT holen (nicht für das Demo-Konto) |
| GET | `/api/Auth/Me` | 🔒 | Eigenes Konto, `isDemo` und nächstes Demo-Zurücksetzen |
| POST | `/api/Auth/ChangePassword` | 🔒 | Eigenes Passwort ändern (nicht im Demo-Konto) |
| GET | `/api/GreenAreas/GetAll` | 🔒 | Eigene Grünflächen |
| POST | `/api/GreenAreas/Create` | 🔒 | Grünfläche anlegen |
| PUT / DELETE | `/api/GreenAreas/{id}` | 🔒 | Ändern / löschen (kaskadierend) |
| GET | `/api/Trees/GetAll` | 🔒 | Alle eigenen Bäume |
| GET | `/api/Trees/GetByGreenAreaId/{id}` | 🔒 | Bäume einer Fläche |
| GET | `/api/Trees/GetLastCreatedTree` | 🔒 | Vorbelegung für neuen Baum |
| POST | `/api/Trees/Create` | 🔒 | Baum anlegen |
| PUT / DELETE | `/api/Trees/{id}` | 🔒 | Ändern / löschen (mit Kontrollen und Bildern) |
| GET | `/api/Inspections/GetAll` | 🔒 | Alle eigenen Kontrollen |
| GET | `/api/Inspections/ByTreeId/{treeId}` | 🔒 | Kontrollen eines Baums |
| GET | `/api/Inspections/{id}` | 🔒 | Eine Kontrolle |
| POST | `/api/Inspections/Create` | 🔒 | Kontrolle speichern |
| PUT / DELETE | `/api/Inspections/{id}` | 🔒 | Nur am Erstellungstag |
| GET | `/api/ArboriculturalMeasures/GetAll` | 🔒 | Maßnahmenkatalog |
| POST | `/api/ArboriculturalMeasures/Create` | 🔒 | Maßnahme anlegen |
| PUT / DELETE | `/api/ArboriculturalMeasures/{id}` | 🔒 | Ändern / löschen |
| GET | `/api/Images/GetImages/{treeId}` | 🔒 | Bild-Metadaten |
| GET | `/api/Images/{id}/content` | 🔒 | Bilddatei, cachebar mit ETag |
| POST | `/api/Images/CreateImage` | 🔒 | Bild hochladen (Base64 in JSON) |
| PUT / DELETE | `/api/Images/{id}` | 🔒 | Ersetzen (neue ID) / löschen |
| GET | `/api/ShareLinks/ByGreenArea/{id}` | 🔒 | Aktive Kunden-Links |
| POST | `/api/ShareLinks/Create` | 🔒 | Kunden-Link erzeugen |
| DELETE | `/api/ShareLinks/{id}` | 🔒 | Widerrufen |
| GET | `/api/Public/Share/{token}` | | Kundenansicht (Rate Limit) |
| GET | `/api/Public/Share/{token}/Images/{imageId}` | | Bild für Kundenansicht |
| GET | `/api/InspectionSuggestions/Status` | 🔒 | Ist die KI eingerichtet? |
| POST | `/api/InspectionSuggestions/Analyze` | 🔒 | KI-Vorschlag (multipart, Rate Limit) |
| POST | `/api/TreeSuggestions/Analyze` | 🔒 | KI-Vorschlag für „Baum anlegen“ (multipart, Rate Limit) |
| GET | `/api/Features` | 🔒 | Tarif, Grenzen und eingeschaltete Feature-Flags des Nutzers |
| GET | `/api/Announcements/Active` | 🔒 | Aktive Ankündigungen für den Nutzer |
| GET | `/` | | Lebenszeichen „BMS Backend API is running!“ |

Admin-Endpunkte, alle mit Policy `AdminOnly` (🛡 = JWT mit Rolle `Admin`, 401 ohne Token, 403 für normale Nutzer):

| Methode | Pfad | Zweck |
|---|---|---|
| GET | `/api/Admin/Me` | Angemeldeter Admin |
| GET | `/api/Admin/Stats`, `/api/Admin/Stats/Activity?days=` | Kennzahlen, Tagesverlauf |
| GET | `/api/Admin/Users?filter=`, `/api/Admin/Users/{id}` | Nutzerübersicht und Details mit Nutzung, Abo, Rechnungen |
| PUT | `/api/Admin/Users/{id}/Role` | Rolle `User` oder `Admin` setzen |
| POST | `/api/Admin/Users/{id}/Suspend`, `/Unsuspend` | Sperren, entsperren |
| PUT / DELETE | `/api/Admin/Users/{id}/Subscription` | Abo und eigene Grenzen setzen, entfernen |
| GET | `/api/Admin/Users/Export` | CSV |
| GET / DELETE | `/api/Admin/ShareLinks`, `/api/Admin/ShareLinks/{id}` | Alle Kunden-Links (ohne Token), widerrufen |
| GET | `/api/Admin/AuditLog?action=` | Audit-Log |
| GET / POST / PUT / DELETE | `/api/Admin/Plans` | Tarife |
| GET / POST / DELETE | `/api/Admin/Invoices`, `PUT /{id}/Status`, `POST /Generate`, `GET /Export` | Rechnungen |
| GET / POST / PUT / DELETE | `/api/Admin/FeatureFlags` | Feature-Flags |
| GET / POST / PUT / DELETE | `/api/Admin/Announcements` | Ankündigungen |
| GET | `/api/Admin/AiUsage?days=` | KI-Nutzung und geschätzte Kosten |
| GET | `/api/Admin/System/Status` | Datenbank, KI-Dienst, Konfiguration |
| GET / PUT | `/api/Admin/System/Settings` | KI-Kosten je Aufruf, Rechnungspräfix, USt, Testphase |

## 8. Deployment auf Railway

### 8.1 Aufbau

Ein Railway-Projekt **BMS** mit zwei Umgebungen, **production** und **Demo**. Jede Umgebung hat dieselben vier Dienste, dazu kommt der neue Dienst `admin-dashboard` (siehe [8.4](#84-railway-checkliste-admin-dashboard)). Alle Code-Dienste bauen aus diesem Repo, Branch `main`. Alle laufen in `europe-west4`, mit App-Sleeping (schlafen ohne Verkehr, erste Anfrage weckt sie).

| Railway-Dienst | Root-Verzeichnis | Watch Paths | Builder | Öffentliche Domain (production / Demo) | Privater Name |
|---|---|---|---|---|---|
| `BMS-Frontnend-React-` | `/frontend` | `/frontend/**` | Nixpacks (`frontend/nixpacks.toml`) | `baum-verwaltungs-system.up.railway.app` / `bms-frontnend-react-demo.up.railway.app` | `bms-frontnend-react` |
| `BMS BACKEND` | `/backend` | `/backend/**` | Nixpacks laut Dienst-Einstellung, `backend/Dockerfile` liegt bei | `spring-boot-production-8988.up.railway.app` / `bms-backend-demo.up.railway.app` | `spring-boot` (historischer Name) |
| `ai-service` | `/ai-service` | `/ai-service/**` | Dockerfile | keine | über `AI_SERVICE_URL` |
| `admin-dashboard` (neu) | `/admin-dashboard` | `/admin-dashboard/**` | Nixpacks (`admin-dashboard/nixpacks.toml`) | wird beim Anlegen vergeben | – |
| `Postgres` | – | – | Image `postgres-ssl:17` | keine | – |

Durch die Watch Paths baut ein Push auf `main` nur die Dienste neu, deren Ordner sich geändert hat. Eine reine README-Änderung im Wurzelordner löst also keinen Build aus.

```mermaid
flowchart LR
    PR[Pull Request] -->|Merge| M[main]
    M -->|Änderung in /frontend/**| F1[Frontend production]
    M -->|Änderung in /frontend/**| F2[Frontend Demo]
    M -->|Änderung in /backend/**| B1[Backend production]
    M -->|Änderung in /backend/**| B2[Backend Demo]
    M -->|Änderung in /ai-service/**| A1[ai-service production]
    M -->|Änderung in /ai-service/**| A2[ai-service Demo]
    M -->|Änderung in /admin-dashboard/**| D1[admin-dashboard]
    B1 -->|beim Start| MIG[EF-Migrationen anwenden]
```

Frontend-Build und -Start (aus `frontend/nixpacks.toml`):

```
install: cd vite-react-template-main && npm install --legacy-peer-deps
build:   cd vite-react-template-main && npm run build     # tsc -b && vite build
start:   cd vite-react-template-main && npm run preview -- --host 0.0.0.0 --port ${PORT:-3000}
```

`vite preview` lässt nur die beiden Railway-Domains als Host zu (`preview.allowedHosts` in `vite.config.ts`). Eine neue Domain muss dort eingetragen werden.

### 8.2 Variablen

| Dienst | Variable | Zweck |
|---|---|---|
| Backend | `PGHOST`, `PGPORT`, `PGDATABASE`, `PGUSER`, `POSTGRES_PASSWORD` | Datenbankverbindung (Referenzen auf den Postgres-Dienst) |
| Backend | `AppSettings__Token` | JWT-Signaturschlüssel, mindestens 64 Bytes |
| Backend | `JWT_SECRET_KEY` | Alter Name des Schlüssels, nur Rückfall. Sollte nach der Rotation entfernt werden |
| Backend | `AI_SERVICE_URL` | z. B. `http://<ai-service>.railway.internal:8000` |
| Backend | `AI_SERVICE_TOKEN` | Gemeinsames Geheimnis mit dem KI-Dienst |
| Backend | `CORS_ALLOWED_ORIGINS` | optional, Semikolon-getrennt. **Ergänzt** die Liste aus `appsettings.json` (beide Frontend-Domains, `localhost:5173`, `localhost:5174`), z. B. um die Admin-Domain |
| Backend | `ADMIN_BOOTSTRAP_USERNAMES` | optional, nur für den ersten Admin: bestehende Benutzernamen, die beim Start Admin werden. Danach entfernen |
| ai-service | `GEMINI_API_KEY` | Google-AI-Studio-Key |
| ai-service | `AI_SERVICE_TOKEN` | Muss dem Backend-Wert entsprechen |
| ai-service | `PORT` | `8000` |
| ai-service | `GEMINI_MODEL`, `MAX_IMAGES`, `MAX_IMAGE_BYTES`, `LOG_LEVEL` | optional |
| Frontend | `VITE_API_BASE_URL` | optional, Backend-Adresse zur Build-Zeit. Ohne Variable: Production-Backend |
| admin-dashboard | `VITE_API_BASE_URL` | Backend-Adresse zur Build-Zeit, z. B. `https://spring-boot-production-8988.up.railway.app` |
| admin-dashboard | `ADMIN_ALLOWED_HOSTS` | optional, eigene Domain(s) für `vite preview`, kommagetrennt. `*.up.railway.app` ist immer erlaubt |

Variablen-Änderungen zeigt Railway als „staged changes“. Sie wirken erst nach **Deploy**.

### 8.3 Datenbank-Migrationen

Migrationen werden lokal erzeugt (`dotnet ef migrations add <Name>` im Ordner `backend/`) und eingecheckt. Beim Start wendet das Backend außerhalb von Development alle offenen Migrationen an. Neue Migrationen erzeugt es zur Laufzeit nicht. Schlägt eine Migration fehl, bricht der Start mit einer Ausnahme ab; das steht dann in den Deploy-Logs.

Die Migration `AddUserRolesAndAdminDashboard` fügt `Users.Role` (Standard `User`), `CreatedAt`, `LastLoginAt`, `IsSuspended` und `SuspendedReason` hinzu und legt die Admin-Tabellen an. Sie löscht und ändert keine bestehenden Daten. Bestehende Konten haben kein `CreatedAt`; „neue Nutzer“ zählt also erst ab dem Deploy.

### 8.4 Railway-Checkliste Admin-Dashboard

Nach dem Merge, in dieser Reihenfolge:

1. **Backend deployen** (passiert durch den Merge). In den Deploy-Logs prüfen, dass die Migration `AddUserRolesAndAdminDashboard` durchgelaufen ist.
2. **Ersten Admin festlegen:** Beim Dienst `BMS BACKEND` die Variable `ADMIN_BOOTSTRAP_USERNAMES` auf deinen BMS-Benutzernamen setzen und deployen. Im Log steht danach „… ist jetzt Admin“.
3. **Variable wieder entfernen** und erneut deployen. Die Rolle bleibt in der Datenbank.
4. **Neuen Dienst anlegen:** Im Projekt BMS „New Service → GitHub Repo“, dieses Repo, Branch `main`. In den Einstellungen Root Directory `/admin-dashboard` und Watch Paths `/admin-dashboard/**`. Builder ist Nixpacks (über `nixpacks.toml`).
5. **Variable `VITE_API_BASE_URL`** beim Admin-Dienst setzen, z. B. `https://spring-boot-production-8988.up.railway.app`. Sie wird beim Build eingebaut, also danach neu bauen.
6. **Domain erzeugen** (Settings → Networking → Generate Domain).
7. **CORS:** Beim Backend `CORS_ALLOWED_ORIGINS` auf die Admin-Domain setzen, z. B. `https://bms-admin-production.up.railway.app`, und deployen. Die Liste aus `appsettings.json` bleibt erhalten.
8. **Testen:** Admin-Domain öffnen, mit deinem BMS-Konto anmelden. Unter Systemstatus sollte alles grün sein; der Hinweis zu `ADMIN_BOOTSTRAP_USERNAMES` verschwindet nach Schritt 3.
9. **Aufräumen:** Die Variable `ADMIN_PASSWORD` wird nicht mehr gebraucht und kann beim Backend gelöscht werden.
10. **Optional Demo:** Für die Demo-Umgebung dasselbe mit dem Demo-Backend. Beim Demo-Frontend `VITE_API_BASE_URL=https://bms-backend-demo.up.railway.app` erst setzen, wenn das Demo-Frontend wirklich die Demo-Datenbank nutzen soll; heute sieht es die Production-Daten.

## 9. Lokale Entwicklung

Voraussetzungen: .NET 8 SDK, Node.js 20 oder neuer, optional Python 3.13 für den KI-Dienst.

```bash
# Backend: InMemory-DB, zufälliger JWT-Schlüssel, Scalar-UI unter http://localhost:5290/scalar/v1
cd backend
dotnet run --launch-profile http

# Frontend: http://localhost:5173
cd frontend/vite-react-template-main
npm install --legacy-peer-deps
npm run dev

# Admin-Dashboard: http://localhost:5174
cd admin-dashboard
npm install
npm run dev

# KI-Dienst (optional): http://localhost:8000
cd ai-service
python -m venv .venv && . .venv/bin/activate
pip install -r requirements-dev.txt
GEMINI_API_KEY=... uvicorn app.main:app --reload --port 8000
```

Hinweise:

- Frontend und Admin-Dashboard sprechen mit `npm run dev` standardmäßig mit dem **lokalen Backend** (`http://localhost:5290`). Für ein anderes Backend `VITE_API_BASE_URL` in `.env.local` setzen (Vorlage: `.env.example`).
- Lokal Admin werden: Mit InMemory-Datenbank zuerst in der App registrieren, dann das Backend mit `ADMIN_BOOTSTRAP_USERNAMES=<name>` neu starten. Weil die InMemory-Datenbank beim Neustart leer ist, geht das nur mit echter Postgres (siehe unten) dauerhaft.
- Die InMemory-Datenbank ist nach jedem Neustart leer, und ohne `AppSettings__Token` sind auch alle Tokens ungültig. Für feste Tokens: `export AppSettings__Token=$(openssl rand -base64 64 | tr -d '\n')`.
- Für die KI lokal im Backend `AI_SERVICE_URL=http://localhost:8000` setzen. Ohne `AI_SERVICE_TOKEN` prüft der Dienst kein Token.
- Mit echter Postgres lokal: die PG-Variablen setzen und `ASPNETCORE_ENVIRONMENT=Production` starten. Dann laufen die Migrationen.

## 10. Tests

| Teil | Befehl | Inhalt |
|---|---|---|
| Backend | `cd backend && dotnet test` | xUnit: Auth und Token, Benutzerkontext, Services (Besitzprüfung, Konflikte, Kaskaden, Bearbeitbarkeit am selben Tag), Kunden-Link-Endpunkte, KI-Controller, Rollen-Claim, 401/403 für alle Admin-Endpunkte, keine Selbst-Beförderung über Register, Rollenentzug mit altem Token, Bootstrap, Sperren, Abos, Rechnungen, Flags |
| Frontend | `cd frontend/vite-react-template-main && npm test` | Vitest mit Testing Library und happy-dom: Seiten, Formulare, Kunden-Link, Erinnerungsmail, Hilfe-Chat, Tour, i18n |
| admin-dashboard | `cd admin-dashboard && npm test` | Vitest: Login-Ablauf (Admin, Nicht-Admin, 403, falsche Daten), Guard, Token-Auswertung, `VITE_API_BASE_URL` |
| ai-service | `cd ai-service && pytest` | Endpunkte, Bereinigung, Modellauswahl, Abgleich des Befundkatalogs mit den Backend-Entities |

## 11. Bekannte Eigenheiten und offene Punkte

- **Demo-Frontend nutzt das Production-Backend.** Die Adresse kommt jetzt aus `VITE_API_BASE_URL`. Solange die Variable beim Demo-Frontend nicht gesetzt ist, spricht es weiter mit dem Production-Backend und dessen Datenbank.
- **Zugangsdaten gehen per `mailto:`** aus dem Mailprogramm des Admins. Für automatische Mails (z. B. „Neue Kontoanfrage“ an den Admin) fehlt noch ein Mail-Dienst.
- **Tarifgrenzen werden noch nicht durchgesetzt** (siehe Abschnitt 5). Rechnungen sind reine Datensätze ohne Zahlungsanbieter und ohne PDF.
- **Kaum Fremdschlüssel** zwischen Grünfläche, Baum, Kontrolle und Bild. Die Konsistenz hängt an den Lösch-Routinen in den Services (siehe Abschnitt 5).
- **Bilder in der Datenbank** (`bytea`). Das ist einfach und durch das Caching günstig, lässt aber die Datenbank mit der Zahl der Fotos wachsen. Das Volume ist 5 GB groß.
- **Leaflet von unpkg.com.** Karten brauchen Zugriff auf unpkg.com und OpenStreetMap. Ohne Netz gibt es keine Karte.
- **Privater Name `spring-boot`** des Backends stammt aus einer früheren Version und hat mit dem heutigen Code nichts zu tun.
- **`appsettings.json`** enthält einen alten Platzhalter-Connection-String, den der Code nicht nutzt. Die Verbindung kommt aus den PG-Variablen.

## 12. Herkunft des Monorepos

Die Git-Historie der früheren Einzel-Repos ist vollständig erhalten:

- `frontend/` stammt aus `LucaGS/BMS-Frontnend-React-` (Branch `main`)
- `backend/` ist der bisherige Inhalt dieses Repos (früher `LucaGS/BMS-Backend-ASP-`)
- `ai-service/` kam mit PR #25 dazu

`git log --follow -- backend/Program.cs` zeigt zum Beispiel die Historie einer Datei über den Umzug hinweg.
