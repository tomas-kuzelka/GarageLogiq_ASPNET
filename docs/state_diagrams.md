# Stavové diagramy (State Diagrams) – GarageLogiq

Tento dokument popisuje životní cykly a stavové přechody klíčových doménových entit v aplikaci **GarageLogiq**:
1. **Životní cyklus uživatelského účtu (`User`)**
2. **Životní cyklus relačního tokenu (`RefreshToken`) a detekce zneužití (Reuse Detection)**
3. **Životní cyklus vozidla (`Vehicle`) a kaskádového úklidu příloh**
4. **Životní cyklus a vyhodnocení naléhavosti upomínky (`MaintenanceReminder`)**

---

## 1. Životní cyklus uživatelského účtu (`User`)

Uživatelský účet řídí přístup do systému pomocí dvou příznaků (`EmailConfirmed` a `IsActive`). Neověřený nebo deaktivovaný účet se nemůže přihlásit a při deaktivaci administrátorem či resetu hesla jsou okamžitě revokovány všechny aktivní relační tokeny.

```mermaid
stateDiagram-v2
    direction TB

    state "Čeká na potvrzení e-mailu (EmailConfirmed = false, IsActive = true)" as PendingConfirmation
    state "Aktivní účet (EmailConfirmed = true, IsActive = true)" as Active
    state "Deaktivovaný neověřený účet (EmailConfirmed = false, IsActive = false)" as DeactivatedPending
    state "Deaktivovaný účet (EmailConfirmed = true, IsActive = false)" as Deactivated

    [*] --> PendingConfirmation : POST /auth/register (vydán SHA-256 UserActionToken)

    PendingConfirmation --> PendingConfirmation : POST /auth/resend-confirmation (zneplatní starý token, vydá nový)
    PendingConfirmation --> Active : POST /auth/confirm-email (platný a neexpirovaný token)
    PendingConfirmation --> DeactivatedPending : PATCH /admin/users/{id}/status (IsActive = false)

    DeactivatedPending --> PendingConfirmation : PATCH /admin/users/{id}/status (IsActive = true)

    Active --> Active : POST /auth/login (aktualizace LastLoginAtUtc + nový RefreshToken)
    Active --> Active : POST /auth/reset-password (změna PasswordHash + revokace všech RefreshTokenů)
    Active --> Deactivated : PATCH /admin/users/{id}/status (IsActive = false + revokace všech RefreshTokenů)

    Deactivated --> Active : PATCH /admin/users/{id}/status (IsActive = true)
```

---

## 2. Životní cyklus `RefreshToken` a ochrana proti krádeži (Reuse Detection)

Každý refresh token je uložen výhradně jako kryptografický otisk `SHA-256`. Při každém obnovení relace probíhá **rotace tokenu** (`ReplacedByTokenId`). Pokud útočník (nebo kompromitovaný klient) odešle již dříve rotovaný token, systém detekuje **Token Reuse Attack** a okamžitě zneplatní všechny aktivní relace daného uživatele.

```mermaid
stateDiagram-v2
    direction TB

    state "Aktivní relace (RevokedAtUtc == null, ExpiresAtUtc > UtcNow)" as Active
    state "Rotovaný token (RevokedAtUtc != null, ReplacedByTokenId != null)" as Rotated
    state "Odvolaný token (RevokedAtUtc != null, ReplacedByTokenId == null)" as Revoked
    state "Expirovaný token (ExpiresAtUtc <= UtcNow)" as Expired
    state "Bezpečnostní incident: Reuse Detection (Revokace všech tokenů uživatele)" as Compromised

    [*] --> Active : POST /auth/login nebo rotace při /auth/refresh

    Active --> Rotated : POST /auth/refresh (vydán nový pár JWT + RefreshToken)
    Active --> Revoked : POST /auth/logout | Reset hesla | Deaktivace účtu
    Active --> Expired : Uplynutí 7 dnů platnosti

    Rotated --> Compromised : Opakovaný pokus o POST /auth/refresh se starým tokenem!

    Revoked --> [*] : Odmítnuto (HTTP 401 Unauthorized)
    Expired --> [*] : Odmítnuto (HTTP 401 Unauthorized)
    Compromised --> [*] : User.RevokeAllRefreshTokens() + HTTP 401 Unauthorized
```

---

## 3. Životní cyklus vozidla (`Vehicle`)

Aktivní vozidlo povoluje plné operace zápisu (tankování, servis, upomínky, nahrávání příloh) a průběžně synchronizuje `CurrentOdometer` podle nejvyššího zaznamenaného nájezdu. Archivované vozidlo je zamčeno proti úpravám (`VehicleErrors.Archived`), ale jeho historická data a statistiky TCO zůstávají plně dostupné pro čtení.

```mermaid
stateDiagram-v2
    direction TB

    state "Aktivní vozidlo (IsArchived = false)" as Active {
        state "Synchronizovaný tachometr" as Synced
        Synced --> Synced : Zápis / úprava / smazání tankování či servisu (přepočet CurrentOdometer)
        Synced --> Synced : Nahrání / stažení / smazání přílohy
        Synced --> Synced : Správa servisních upomínek
    }

    state "Archivované vozidlo (IsArchived = true, Read-Only)" as Archived
    state "Smazané vozidlo (Kaskádové smazání v DB + úklid příloh z disku)" as Deleted

    [*] --> Active : POST /vehicles (VehicleCreatedDomainEvent)

    Active --> Archived : PATCH /vehicles/{id}/archive
    Archived --> Active : PATCH /vehicles/{id}/restore

    Archived --> Archived : Čtení detailu, historie a TCO statistik (zápisy vrací HTTP 409 Conflict)

    Active --> Deleted : DELETE /vehicles/{id} (VehicleDeletedDomainEvent)
    Archived --> Deleted : DELETE /vehicles/{id} (VehicleDeletedDomainEvent)

    Deleted --> [*] : Po DB commitu handler smaže binární soubory přes IFileStorage
```

---

## 4. Životní cyklus a vyhodnocení naléhavosti upomínky (`MaintenanceReminder`)

Upomínka kombinuje perzistentní stav splnění (`CompletedAtUtc`) s dynamickým vyhodnocením naléhavosti při dotazu (`EvaluateStatus`) vůči aktuálnímu datu a aktuálnímu stavu tachometru vozidla. Při splnění opakující se upomínky (`IsRecurring = true`) se automaticky vygeneruje navazující cyklus.

```mermaid
stateDiagram-v2
    direction TB

    state "Nadcházející (Upcoming: zbývá > 30 dní A > 1 000 km)" as Upcoming
    state "Blíží se termín (DueSoon: zbývá <= 30 dní NEBO <= 1 000 km)" as DueSoon
    state "Po termínu (Overdue: dnes > DueDate NEBO tachometr >= DueOdometer)" as Overdue
    state "Kontrola opakování (IsRecurring?)" as CheckRecurring <<choice>>
    state "Splněno (Completed: jednorázová upomínka uzavřena)" as Completed
    state "Splněno + vytvořen další cyklus (Completed + nový Upcoming záznam)" as CompletedRecurring

    [*] --> Upcoming : POST /vehicles/{id}/reminders

    Upcoming --> DueSoon : Plynutí času (<= 30 dní) nebo růst nájezdu (<= 1 000 km)
    Upcoming --> Overdue : Skokové překročení data nebo nájezdu
    DueSoon --> Overdue : Překročení DueDate nebo DueOdometer

    Upcoming --> CheckRecurring : POST /complete nebo vazba CompletedReminderId ze servisu
    DueSoon --> CheckRecurring : POST /complete nebo vazba CompletedReminderId ze servisu
    Overdue --> CheckRecurring : POST /complete nebo vazba CompletedReminderId ze servisu

    CheckRecurring --> Completed : IsRecurring == false
    CheckRecurring --> CompletedRecurring : IsRecurring == true (nové DueDate += IntervalMonths, DueOdometer = Odometer + IntervalKm)

    Completed --> [*]
    CompletedRecurring --> Upcoming : Nová instance MaintenanceReminder uložena v téže transakci
```
