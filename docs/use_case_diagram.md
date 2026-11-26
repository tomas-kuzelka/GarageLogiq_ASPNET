# GarageLogiq – Use Case diagram a katalog případů užití

Tento dokument zachycuje funkční pohled na systém **GarageLogiq** z perspektivy jednotlivých aktérů (rolí) a vztahů mezi případy užití. Navazuje na [Architektonický návrh a postup vývoje](./architecture_and_roadmap.md).

---

## 1. Přehled aktérů

| Aktér | Popis role a oprávnění |
| :--- | :--- |
| **Nepřihlášený uživatel (Host)** | Anonymní klient přistupující k veřejným autentizačním endpointům (registrace, potvrzení e-mailu, přihlášení, obnova zapomenutého hesla). |
| **Přihlášený uživatel (`User`)** | Registrovaný uživatel s potvrzeným a aktivním účtem. Spravuje svůj profil, svá vozidla, evidenci tankování/nabíjení, záznamy údržby, servisní připomínky, přílohy a prohlíží provozní statistiky. |
| **Administrátor (`Admin`)** | Dědí všechna oprávnění běžného přihlášeného uživatele a navíc má přístup ke správě uživatelských účtů v systému (přehled uživatelů, aktivace a deaktivace účtů). |

---

## 2. Celkový Use Case diagram (aktéři a funkční moduly)

```mermaid
flowchart LR
    Guest(["Nepřihlášený uživatel (Host)"])
    User(["Přihlášený uživatel (User)"])
    Admin(["Administrátor (Admin)"])

    Admin -. "dědí oprávnění" .-> User

    subgraph System["Systém GarageLogiq (REST API)"]
        direction TB

        subgraph AuthModule["Autentizace a účet"]
            UC01(["UC-01 Registrace účtu"])
            UC02(["UC-02 Potvrzení e-mailu"])
            UC03(["UC-03 Přihlášení a obnova JWT tokenu"])
            UC04(["UC-04 Obnova zapomenutého hesla"])
            UC05(["UC-05 Správa profilu a změna hesla"])
            UC06(["UC-06 Odhlášení (zařízení / všechna zařízení)"])
        end

        subgraph VehicleModule["Správa vozidel"]
            UC07(["UC-07 Založení a úprava vozidla"])
            UC08(["UC-08 Přehled a detail vozidel"])
            UC09(["UC-09 Samostatná aktualizace tachometru"])
            UC10(["UC-10 Archivace a obnovení vozidla"])
            UC11(["UC-11 Trvalé smazání vozidla"])
        end

        subgraph FuelModule["Tankování a nabíjení"]
            UC12(["UC-12 Zápis a správa tankování / nabíjení"])
            UC13(["UC-13 Přehled historie tankování a spotřeby"])
        end

        subgraph MaintenanceModule["Údržba a připomínky"]
            UC14(["UC-14 Zápis a správa záznamu údržby"])
            UC15(["UC-15 Přehled a filtrování historie údržby"])
            UC16(["UC-16 Správa servisních připomínek (intervalů)"])
            UC17(["UC-17 Ruční splnění připomínky"])
        end

        subgraph FilesAndStatsModule["Přílohy a analytika"]
            UC18(["UC-18 Nahrání, stažení a smazání přílohy"])
            UC19(["UC-19 Zobrazení statistik nákladů (TCO) a spotřeby"])
        end

        subgraph AdminModule["Administrace"]
            UC20(["UC-20 Přehled registrovaných uživatelů"])
            UC21(["UC-21 Aktivace / Deaktivace účtu uživatele"])
        end
    end

    Guest --> UC01
    Guest --> UC02
    Guest --> UC03
    Guest --> UC04

    User --> UC05
    User --> UC06
    User --> UC07
    User --> UC08
    User --> UC09
    User --> UC10
    User --> UC11
    User --> UC12
    User --> UC13
    User --> UC14
    User --> UC15
    User --> UC16
    User --> UC17
    User --> UC18
    User --> UC19

    Admin --> UC20
    Admin --> UC21
```

---

## 3. Detailní doménové vazby (`include` a `extend`)

Následující diagram znázorňuje vnitřní vazby mezi klíčovými doménovými případy užití – tedy které kontroly se spouštějí **vždy (`include`)** a které chování je **podmíněné / volitelné (`extend`)**:

```mermaid
flowchart LR
    UC12(["UC-12 Zápis tankování / nabíjení"])
    UC14(["UC-14 Zápis záznamu údržby"])
    UC11(["UC-11 Trvalé smazání vozidla"])
    UC18(["UC-18 Správa přílohy (PDF / foto)"])

    INC_Access(["Ověření přístupu k vozidlu (IVehicleAccessService)"])
    INC_Odo(["Kontrola časové osy tachometru a aktualizace maxima"])
    INC_Fuel(["Validace povoleného paliva vozu (primární / sekundární)"])
    INC_Clean(["Fyzický úklid souborů příloh z úložiště (IFileStorage)"])

    EXT_Curr(["Přepočet cizí měny do hlavní měny vozu"])
    EXT_Cons(["Výpočet spotřeby metodou plná-plná"])
    EXT_Items(["Rozpad servisu na položky dílů a práce"])
    EXT_Rem(["Splnění připomínky a posun opakovaného intervalu"])

    UC12 -. "include" .-> INC_Access
    UC12 -. "include" .-> INC_Odo
    UC12 -. "include" .-> INC_Fuel

    UC14 -. "include" .-> INC_Access
    UC14 -. "include" .-> INC_Odo

    UC11 -. "include" .-> INC_Access
    UC11 -. "include" .-> INC_Clean

    EXT_Curr -. "extend (při platbě v cizí měně)" .-> UC12
    EXT_Curr -. "extend (při platbě v cizí měně)" .-> UC14
    EXT_Cons -. "extend (při tankování do plné nádrže)" .-> UC12
    EXT_Items -. "extend (jsou-li zadány díly/práce)" .-> UC14
    EXT_Rem -. "extend (je-li servis provázán s připomínkou)" .-> UC14
    UC18 -. "extend (přiložení dokladu)" .-> UC12
    UC18 -. "extend (přiložení faktury)" .-> UC14
```

---

## 4. Strukturovaný katalog případů užití

| ID | Název případu užití | Aktér | Stručný popis a hlavní doménová pravidla |
| :--- | :--- | :--- | :--- |
| **UC-01** | Registrace účtu | Host | Založení účtu s unikátním e-mailem, bezpečné zahashování hesla a odeslání potvrzovacího tokenu přes `IEmailSender`. |
| **UC-02** | Potvrzení e-mailu | Host | Ověření jednorázového verifikačního tokenu a aktivace e-mailové adresy účtu. |
| **UC-03** | Přihlášení a obnova tokenu | Host / User | Ověření přihlašovacích údajů (aktivní účet + potvrzený e-mail), vydání JWT Access Tokenu a rotačního Refresh Tokenu. |
| **UC-04** | Obnova zapomenutého hesla | Host | Vygenerování časově omezeného reset tokenu (`IEmailSender`) a následné nastavení nového hesla se zneplatněním starých relací. |
| **UC-05** | Správa profilu a změna hesla | User | Zobrazení a úprava jména uživatele; změna hesla po ověření stávajícího hesla. |
| **UC-06** | Odhlášení | User | Zneplatnění (revokace) aktuálního Refresh Tokenu nebo všech aktivních tokenů uživatele napříč zařízeními. |
| **UC-07** | Založení a úprava vozidla | User | Vytvoření vozu s definicí hlavní měny (`BaseCurrency`), počátečního nájezdu, primárního a volitelného sekundárního paliva (LPG, CNG, PHEV), SPZ a VIN. |
| **UC-08** | Přehled a detail vozidel | User | Stránkovaný seznam aktivních či archivovaných vozidel uživatele a detail vozu se základním souhrnem. |
| **UC-09** | Aktualizace tachometru | User | Samostatný zápis aktuálního stavu tachometru (nesmí být nižší než dosavadní evidované maximum na časové ose). |
| **UC-10** | Archivace a obnovení vozidla | User | Přepnutí stavu `IsArchived` pro prodaná/odstavená vozidla při plném zachování historie nákladů. |
| **UC-11** | Trvalé smazání vozidla | User | Fyzické odstranění vozidla a všech jeho podřízených záznamů z DB včetně smazání souborů příloh z `IFileStorage`. |
| **UC-12** | Zápis a správa tankování | User | Evidence tankování/nabíjení (i zpětně z účtenky) s validací paliva vozu, časové osy km, cizí měny a přepočtem spotřeby „plná–plná“ (`IsFullTank`, `MissedPreviousFueling`). |
| **UC-13** | Historie tankování a spotřeby | User | Stránkovaný přehled tankování s vypočtenou spotřebou na úsek (`l/100 km`, `kg/100 km`, `kWh/100 km`). |
| **UC-14** | Zápis a správa údržby | User | Evidence servisního úkonu (celková cena nebo součet položek `MaintenanceItem`), podpora zpětného zápisu, cizí měny a volitelného navázání na připomínku. |
| **UC-15** | Historie údržby | User | Stránkovaný a filtrovaný přehled servisních záznamů (dle kategorie úkonu, časového období, řazení). |
| **UC-16** | Správa servisních připomínek | User | Definice jednorázových nebo opakujících se intervalů (dle km a/nebo měsíců) a vyhodnocení stavu (`Upcoming`, `DueSoon`, `Overdue`). |
| **UC-17** | Splnění připomínky | User | Označení připomínky za splněnou (ručně nebo automaticky ze servisu `UC-14`) a u opakovaného intervalu vygenerování dalšího termínu. |
| **UC-18** | Správa příloh | User | Nahrání, autorizované stažení a smazání PDF faktur či fotek účtenek u záznamů údržby a tankování. |
| **UC-19** | Statistiky provozu (TCO) | User | Přehled celkových nákladů v hlavní měně vozu (palivo vs. servis, rozpad po kategoriích a rocích), průměrné spotřeby dle paliv a nákladů na 1 km. |
| **UC-20** | Přehled uživatelů | Admin | Stránkovaný výpis registrovaných uživatelů systému a jejich stavu. |
| **UC-21** | Aktivace / Deaktivace účtu | Admin | Zablokování nebo odblokování uživatelského účtu (při deaktivaci dojde i k revokaci aktivních Refresh Tokenů). |
