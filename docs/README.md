# Dokumentace a Mermaid diagramy projektu GarageLogiq

Tato složka obsahuje ucelenou architektonickou, analytickou a návrhovou dokumentaci backendu **GarageLogiq** včetně kompletní sady diagramů ve formátu **Mermaid** (kompatibilní s GitHubem, GitLabem, VS Code, JetBrains Riderem i nástrojem Mermaid Live Editor).

---

## Přehled dokumentů a diagramů

| Soubor | Typ Mermaid diagramů | Obsah dokumentu |
| :--- | :--- | :--- |
| [architecture_and_roadmap.md](./architecture_and_roadmap.md) | `flowchart` | Původní architektonický návrh projektu, doménová pravidla, technologický stack, ADR rozhodnutí a fázovaný plán vývoje. |
| [use_case_diagram.md](./use_case_diagram.md) | `flowchart LR`, `flowchart TD` | Hierarchie aktérů (*Neregistrovaný návštěvník*, *Uživatel*, *Administrátor*), celkový Use Case diagram, detailní vazby `<<include>>` / `<<extend>>` a katalog případů užití `UC-01` až `UC-21`. |
| [system_architecture_diagram.md](./system_architecture_diagram.md) | `flowchart TB`, `flowchart LR` | Systémový kontext (C4 Level 1), vrstvy Clean Architecture a komponenty (C4 Level 2/3), kontejnerové a lokální nasazení (Deployment Diagram) a tříúrovňová testovací pyramida. |
| [database_er_diagram.md](./database_er_diagram.md) | `erDiagram` | Fyzické relační schéma databáze PostgreSQL pro všech 9 tabulek v `snake_case`, kardinality, kaskádová pravidla cizích klíčů, indexy a optimistické zamykání přes systémový sloupec `xmin`. |
| [class_diagrams.md](./class_diagrams.md) | `classDiagram` | UML třídní diagramy doménových primitiv (`Entity`, `AggregateRoot`, `Result<T>`, `Error`, `CostEntry`), hlavního doménového modelu (`User`, `Vehicle`, `FuelingRecord`, `MaintenanceRecord`, `MaintenanceReminder`, `Attachment`) a CQRS pipeline s dekorátory. |
| [state_diagrams.md](./state_diagrams.md) | `stateDiagram-v2` | Stavové automaty životního cyklu účtu `User`, relačního `RefreshToken` (včetně *Reuse Detection*), vozidla `Vehicle` (*Active* / *Archived* / *Deleted*) a servisních upomínek `MaintenanceReminder`. |
| [sequence_diagrams.md](./sequence_diagrams.md) | `sequenceDiagram` | Časové sekvence pro autentizaci a rotaci tokenů, zpětný zápis tankování v cizí měně (`EUR`) s přepočtem spotřeby, položkový servis plnící opakující se upomínku a post-commit mazání příloh přes `DomainEventsInterceptor`. |
| [algorithm_flowcharts.md](./algorithm_flowcharts.md) | `flowchart TD` | Vývojové diagramy průchodu HTTP požadavku do RFC 9457 `ProblemDetails`, algoritmu spotřeby metodou **plná–plná**, křížové kontroly časové osy tachometru a binární validace **magic bytes** u příloh. |
| [git_workflow_diagram.md](./git_workflow_diagram.md) | `gitGraph`, `flowchart LR` | Graf skutečné fázované Git historie projektu (`init` až `v1.0.0`), strategie větvení pro další rozvoj, CI/CD Quality Gate a pravidla Conventional Commits. |

---

## Rychlá orientace podle role

- **Architekt / Tech Lead:** Začněte v [system_architecture_diagram.md](./system_architecture_diagram.md) a [architecture_and_roadmap.md](./architecture_and_roadmap.md).
- **Backend vývojář (.NET / DDD):** Prostudujte [class_diagrams.md](./class_diagrams.md), [sequence_diagrams.md](./sequence_diagrams.md) a [algorithm_flowcharts.md](./algorithm_flowcharts.md).
- **Databázový specialista:** Kompletní fyzický model najdete v [database_er_diagram.md](./database_er_diagram.md).
- **Produktový analytik / QA tester:** Přehled aktérů, scénářů a stavových přechodů je v [use_case_diagram.md](./use_case_diagram.md) a [state_diagrams.md](./state_diagrams.md).
