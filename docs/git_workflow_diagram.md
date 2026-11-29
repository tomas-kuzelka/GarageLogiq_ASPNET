# Git Workflow, historie fází a CI/CD Quality Gate – GarageLogiq

Tento dokument zachycuje strategii verzování projektu **GarageLogiq**, skutečnou fázovanou historii vývoje v Gitu (`gitGraph`), pravidla **Conventional Commits** a třístupňovou kontrolu kvality před začleněním změn do hlavní větve `main`.

---

## 1. Git Graph – Fázovaná výstavba projektu a model větvení

Projekt byl budován inkrementálně po ucelených doménových řezech (*Feature Slices*), kde každá fáze prošla kompilací s nulovými varováními a automatizovanými testy. Navazující rozvoj využívá krátkodobé větve (`feat/*`, `fix/*`, `docs/*`, `refactor/*`) slučované do `main` po splnění všech kontrol.

```mermaid
gitGraph
    commit id: "abae6b6: chore: init (.NET 10 + Clean Arch)"
    commit id: "4179c1c: feat(auth): JWT, RefreshToken, Admin"
    commit id: "0da2490: feat(vehicles): agregát Vehicle, VIN"
    commit id: "23e402f: feat(fuelings): spotřeba plná-plná"
    commit id: "a71308d: feat(maintenance): servisy a položky"
    commit id: "22cfcae: feat(reminders-stats): upomínky a TCO"
    commit id: "99aad94: feat(attachments): magic-bytes přílohy"
    commit id: "6e54c42: chore(polish): Docker, seed, README" tag: "v1.0.0"
    branch docs/mermaid-diagrams
    checkout docs/mermaid-diagrams
    commit id: "docs: kompletní sada Mermaid diagramů"
    checkout main
    merge docs/mermaid-diagrams id: "merge: dokumentace v docs"
    branch feat/vehicle-sharing
    checkout feat/vehicle-sharing
    commit id: "feat(sharing): rozšíření IVehicleAccessService"
    commit id: "test(sharing): unit a integrační testy"
    checkout main
    merge feat/vehicle-sharing id: "merge: PR po průchodu CI Quality Gate"
```

---

## 2. CI/CD Quality Gate – Kontrola kvality před začleněním do `main`

Žádná změna nesmí porušit hranice Clean Architecture, vygenerovat jediné varování kompilátoru ani rozbít doménové či databázové scénáře.

```mermaid
flowchart LR
    Push(["Git Push / Pull Request"]) --> Build["1. Kompilace a statická analýza (TreatWarningsAsErrors + XML Docs)"]
    Build --> Arch["2. ArchitectureTests (NetArchTest kontrola vrstev a zapouzdření)"]
    Arch --> Unit["3. UnitTests (63 rychlých doménových a aplikačních testů)"]
    Unit --> Int["4. IntegrationTests (PostgreSQL + Respawn E2E HTTP scénáře)"]
    Int --> Docker["5. Kontrola sestavení produkčního multi-stage Docker obrazu"]
    Docker --> Merge(["Schválení a Merge do větve main"])
```

---

## 3. Konvence commit zpráv (Conventional Commits)

| Prefix | Účel použití | Příklad z projektu GarageLogiq |
| :--- | :--- | :--- |
| `feat(<oblast>):` | Nová doménová funkcionalita nebo API endpoint | `feat(fuelings): implement fueling domain, full-to-full consumption calculator` |
| `fix(<oblast>):` | Oprava chyby nebo okrajového stavu | `fix(persistence): capture domain events before deleted entity detachment` |
| `refactor(<oblast>):` | Úprava vnitřní struktury bez změny chování | `refactor(vehicles): extract cross-entity odometer timeline service` |
| `test(<oblast>):` | Doplnění unit, architektonických nebo integračních testů | `test(attachments): verify physical file cleanup after vehicle deletion` |
| `docs:` | Dokumentace, ADR záznamy a Mermaid diagramy | `docs: add Mermaid architecture, ER, UML, state, sequence and flowchart diagrams` |
| `chore(<oblast>):` | Sestavení, Docker, NuGet balíčky, seedování a konfigurace | `chore(polish): add database initializer, sample garage seeder, Docker setup` |
