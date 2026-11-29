# GarageLogiq – Fyzický ER diagram databáze (PostgreSQL)

Tento dokument popisuje skutečné fyzické databázové schéma v **PostgreSQL** vytvářené pomocí EF Core 10 migrací s konvencí `snake_case` (`UseSnakeCaseNamingConvention()`).

---

## 1. Kompletní Entity-Relationship (ER) diagram

```mermaid
erDiagram
    USERS ||--o{ REFRESH_TOKENS : "owns (CASCADE)"
    USERS ||--o{ USER_ACTION_TOKENS : "requests (CASCADE)"
    USERS ||--o{ VEHICLES : "owns (CASCADE)"

    VEHICLES ||--o{ FUELING_RECORDS : "logs (CASCADE)"
    VEHICLES ||--o{ MAINTENANCE_RECORDS : "logs (CASCADE)"
    VEHICLES ||--o{ MAINTENANCE_REMINDERS : "schedules (CASCADE)"
    VEHICLES ||--o{ ATTACHMENTS : "scopes (CASCADE)"

    MAINTENANCE_RECORDS ||--o{ MAINTENANCE_ITEMS : "contains (CASCADE)"
    MAINTENANCE_REMINDERS |o--o{ MAINTENANCE_RECORDS : "fulfilled by (SET NULL)"

    MAINTENANCE_RECORDS |o--o{ ATTACHMENTS : "attaches (CASCADE)"
    FUELING_RECORDS |o--o{ ATTACHMENTS : "attaches (CASCADE)"

    USERS {
        uuid id PK "UUIDv7"
        varchar_254 email UK "Normalized lowercase"
        varchar_512 password_hash "PBKDF2-HMAC-SHA512"
        varchar_120 full_name
        varchar_32 role "User | Admin"
        boolean email_confirmed
        boolean is_active
        timestamptz created_at_utc
        timestamptz updated_at_utc "nullable"
        xid xmin "Optimistic concurrency"
    }

    REFRESH_TOKENS {
        uuid id PK "UUIDv7"
        uuid user_id FK
        varchar_64 token_hash UK "SHA-256 hex"
        timestamptz created_at_utc
        timestamptz expires_at_utc
        timestamptz revoked_at_utc "nullable"
        varchar_64 replaced_by_token_hash "nullable (rotation chain)"
    }

    USER_ACTION_TOKENS {
        uuid id PK "UUIDv7"
        uuid user_id FK
        varchar_32 purpose "EmailConfirmation | PasswordReset"
        varchar_64 token_hash UK "SHA-256 hex"
        timestamptz created_at_utc
        timestamptz expires_at_utc
        timestamptz consumed_at_utc "nullable"
    }

    VEHICLES {
        uuid id PK "UUIDv7"
        uuid owner_id FK
        varchar_100 name
        varchar_60 make
        varchar_80 model
        int manufacture_year
        varchar_15 license_plate "nullable"
        varchar_17 vin "nullable (ISO 3779)"
        varchar_32 primary_fuel_type
        varchar_32 secondary_fuel_type "nullable (LPG/CNG/PHEV)"
        varchar_3 base_currency "ISO 4217 (napr. CZK)"
        int initial_odometer_km
        int current_odometer_km
        boolean is_archived
        varchar_1000 notes "nullable"
        timestamptz created_at_utc
        timestamptz updated_at_utc "nullable"
        xid xmin "Optimistic concurrency"
    }

    FUELING_RECORDS {
        uuid id PK "UUIDv7"
        uuid vehicle_id FK
        timestamptz fueled_at_utc
        int odometer_km
        varchar_32 fuel_type
        varchar_24 unit "Liters | Kilograms | KilowattHours"
        numeric_10_3 quantity
        numeric_12_3 unit_price
        numeric_12_2 original_amount "ComplexProperty CostEntry"
        varchar_3 original_currency "ComplexProperty CostEntry"
        numeric_12_2 base_amount "ComplexProperty CostEntry"
        boolean is_full_tank
        boolean missed_previous_fueling
        numeric_8_2 consumption_per_100km "nullable"
        varchar_120 station_name "nullable"
        varchar_1000 notes "nullable"
        timestamptz created_at_utc
        timestamptz updated_at_utc "nullable"
        xid xmin "Optimistic concurrency"
    }

    MAINTENANCE_RECORDS {
        uuid id PK "UUIDv7"
        uuid vehicle_id FK
        uuid completed_reminder_id FK "nullable"
        date performed_on
        int odometer_km
        varchar_40 category
        varchar_150 title
        numeric_12_2 original_amount "ComplexProperty CostEntry"
        varchar_3 original_currency "ComplexProperty CostEntry"
        numeric_12_2 base_amount "ComplexProperty CostEntry"
        varchar_120 workshop_name "nullable"
        varchar_2000 notes "nullable"
        timestamptz created_at_utc
        timestamptz updated_at_utc "nullable"
        xid xmin "Optimistic concurrency"
    }

    MAINTENANCE_ITEMS {
        uuid id PK "UUIDv7"
        uuid maintenance_record_id FK
        varchar_150 name
        numeric_12_2 original_amount
        varchar_64 part_number "nullable"
        int sort_order
    }

    MAINTENANCE_REMINDERS {
        uuid id PK "UUIDv7"
        uuid vehicle_id FK
        varchar_150 title
        varchar_40 category
        int due_at_odometer_km "nullable"
        date due_on_date "nullable"
        int interval_km "nullable"
        int interval_months "nullable"
        varchar_1000 notes "nullable"
        boolean is_completed
        timestamptz completed_at_utc "nullable"
        int completed_at_odometer_km "nullable"
        timestamptz created_at_utc
        timestamptz updated_at_utc "nullable"
        xid xmin "Optimistic concurrency"
    }

    ATTACHMENTS {
        uuid id PK "UUIDv7"
        uuid vehicle_id FK
        uuid maintenance_record_id FK "nullable (XOR check)"
        uuid fueling_record_id FK "nullable (XOR check)"
        varchar_200 original_file_name
        varchar_64 content_type
        bigint size_bytes
        varchar_260 storage_key UK
        varchar_64 sha256_checksum
        timestamptz uploaded_at_utc
    }
```

---

## 2. Přehled klíčových databázových indexů a integritních omezení

| Tabulka | Index / Omezení | Účel |
| :--- | :--- | :--- |
| `users` | `UNIQUE (email)` | Garantuje unikátnost normalizované e-mailové adresy. |
| `refresh_tokens` | `UNIQUE (token_hash)`, `INDEX (user_id, revoked_at_utc)` | Okamžité vyhledání tokenu při rotaci a hromadné zneplatnění aktivních relací. |
| `user_action_tokens` | `UNIQUE (token_hash)`, `INDEX (user_id, purpose)` | Rychlé ověření verifikačních a resetovacích tokenů. |
| `vehicles` | `UNIQUE (owner_id, vin) WHERE vin IS NOT NULL` | Parciální unikátní index – brání duplicitnímu VIN u stejného vlastníka, ale umožňuje více vozů bez vyplněného VIN i registraci téhož vozu novým majitelem po prodeji. |
| `vehicles` | `INDEX (owner_id, is_archived)` | Rychlé načítání aktivních či archivovaných vozidel uživatele. |
| `fueling_records` | `INDEX (vehicle_id, fueled_at_utc)`, `INDEX (vehicle_id, fuel_type, fueled_at_utc)` | Rychlé dotazy na časovou osu kilometrů a přepočet spotřeby po jednotlivých palivech. |
| `maintenance_records` | `INDEX (vehicle_id, performed_on)`, `INDEX (vehicle_id, category)` | Rychlé stránkování, filtrování dle kategorie a křížová kontrola časové osy tachometru. |
| `maintenance_items` | `INDEX (maintenance_record_id, sort_order)` | Načtení položek faktury v přesném pořadí bez dodatečného řazení. |
| `maintenance_reminders` | `INDEX (vehicle_id, is_completed)` | Bleskový výběr aktivních připomínek pro detail vozu i `/stats`. |
| `attachments` | `CHECK ck_attachments_single_parent` | Databázově vynucuje exkluzivní vazbu (XOR): příloha patří buď právě jednomu `maintenance_record_id`, nebo právě jednomu `fueling_record_id`. |
| Hlavní tabulky | Systémový sloupec `xmin` (`IsRowVersion()`) | Nativní optimistické zamykání PostgreSQL bez režie extra sloupce. |
