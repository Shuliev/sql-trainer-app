# Draft – Spezifikation Importformat „Trainingsdatenbank“

Stand: 2026-12-17 · Status: **Entwurf**. Das Format von `aufgaben.txt` wurde vom Kunden geändert (Blockformat mit `##`/`#` statt `###TRENN###`); dieser Stand ersetzt die Fassung vom 2026-10-22. Abschnitt 1 ist Kundenvorgabe (wörtlich bzw. sinngemäß). Alles mit „Empfehlung“ ist **noch nicht entschieden**.

Entschieden am 2026-12-17 (Team): Themenbereiche sind freier Text, die Anzahl der Aufgaben ist nicht festgelegt (keine Prüfung auf 25 Aufgaben / 5 pro Thema / Nr bis 25). Der Import wandelt einige MySQL-Eigenheiten in `datenbank.sql` automatisch in SQLite um (Abschnitt 4).

Referenzen für das aktuelle Format: die fünf Pakete in `src/SqlTrainer.App/Datenbanken/` und die Anleitung in der App (`src/SqlTrainer.UI/Pages/Guide.razor`, Seite `/guide`).

## 1. Kundenvorgabe

Eine komplette Trainingsdatenbank wird als ZIP hochgeladen:

```
Name_der_Datenbank.zip
├── beschreibung.txt   Beschreibung der DB und des Szenarios
├── er_diagramm.png    ER-Diagramm als PNG
├── datenbank.sql      SQL-Skript: Tabellen erstellen + Beispieldaten einfügen
└── aufgaben.txt       Aufgaben inkl. Hilfestellungen und Musterlösungen
```

### `aufgaben.txt`

UTF-8. Jede Aufgabe steht in einem eigenen **Block**. Ein Block beginnt und endet mit einer Zeile `##`. Die fünf Felder stehen jeweils in einer eigenen Zeile; vor und nach jedem Feld steht eine Zeile `#`:

```
##
#
Nr
#
Themenbereich
#
Aufgabe
#
Hilfestellung
#
Musterlösung
#
##
```

Beispiel (zwei Blöcke, der zweite folgt direkt auf den ersten):

```
##
#
1
#
SELECT
#
Gib alle Filme aus.
#
Verwende SELECT * FROM tabelle.
#
SELECT * FROM film;
#
##
##
#
2
#
SELECT
#
…
```

Der Themenbereich ist freier Text (z. B. `SELECT`, `SELECT-Anweisung` oder ein eigenes Thema wie `Transaktionen`). Aufgaben mit gleichem Themenbereich (Groß-/Kleinschreibung, Leerzeichen und Satzzeichen werden ignoriert) werden zusammen gruppiert; die URL-Kennung wird aus dem Text abgeleitet (`SELECT-Anweisung` → `select-anweisung`). Die Anzahl der Aufgaben ist nicht festgelegt.

Das Importpaket enthält damit auch die Aufgaben (löst die Unklarheit im Kundenauftrag-PDF).

### Anzeigenamen der Kurzbezeichnungen

Themenbereiche werden so angezeigt, wie sie in `aufgaben.txt` stehen. Nur diese Kurzbezeichnungen des ursprünglichen Formats werden auf einen Anzeigenamen abgebildet:

| Key in `aufgaben.txt` | Anzeige in der App (Bezeichnung im Auftrag) |
|---|---|
| `AGGREGAT` | Aggregatfunktionen |
| `GRUPPIERUNG` | GROUP BY |
| `SUBSELECT` | Subselects |

## 2. Zu klärende Lücken (Entscheidung nötig)

Das Format ändert nur der Kunde. Die Punkte hier legen fest, wie die App das Format **auslegt** (tolerantes Lesen), nicht neue Formatregeln.

| # | Frage | Empfehlung |
|---|---|---|
| 1 | Blockerkennung und mehrzeilige Felder | Eine Zeile gilt als Trennzeile, wenn sie nach dem Entfernen von Leerraum genau `##` bzw. `#` ist. Ein Feld ist alles zwischen zwei `#`-Zeilen. Laut Vorgabe ist jedes Feld einzeilig; enthält ein Feld trotzdem mehrere Zeilen, werden sie mit Zeilenumbruch übernommen (eindeutig erkennbar, kein Datenverlust). Feldinhalte werden am Anfang und Ende von Leerraum befreit. Ein Block mit mehr oder weniger als 5 Feldern: Ablehnung mit Blocknummer |
| 2 | Text außerhalb der Blöcke | Leerzeilen zwischen und vor/nach Blöcken werden ignoriert. Anderer Text außerhalb eines Blocks: Ablehnung mit Zeilenangabe. Ein nicht geschlossener Block am Dateiende: Ablehnung |
| 3 | ZIP-Struktur, Dateinamen | Dateien im Root **oder** in genau einem Unterordner (Windows „Komprimierter Ordner“). Dateinamen unabhängig von Groß-/Kleinschreibung: Das braucht echten Code (Vergleich mit `OrdinalIgnoreCase` auf den ZIP-Einträgen), weil unter Linux Dateinamen case-sensitiv sind; es darf nicht am Dateisystem hängen. Gibt es zwei Einträge, die sich nur in der Schreibweise unterscheiden: Ablehnung. Pfadtrenner in Eintragsnamen normalisieren: ZIPs aus Windows-Werkzeugen enthalten teils `\` statt `/`. Zusatzdateien werden ignoriert (Warnung). Fehlt eine der vier Pflichtdateien: Ablehnung. Pfade mit `..` oder absolute Pfade (nach der Normalisierung geprüft): Ablehnung (Zip-Slip). Größenlimit z. B. 50 MB entpackt. Gelesen wird direkt aus dem ZIP-Stream; das Entpacken auf die Platte entfällt, damit Dateinamen aus dem ZIP nie zu Pfaden werden |
| 4 | Encoding von `beschreibung.txt`, `datenbank.sql`, `aufgaben.txt` | Alle Textdateien UTF-8 (BOM toleriert). Anderes Encoding: Ablehnung mit klarer Meldung, kein Raten. Zeilenenden CRLF und LF werden in allen Textdateien akzeptiert (auch gemischt); intern wird auf LF normalisiert, bevor Blöcke erkannt werden |
| 5 | DB-Name, Kollision | Name = ZIP-Dateiname ohne `.zip`; `_` wird in der Anzeige zu Leerzeichen. Existiert der Name bereits: Ablehnung mit Hinweis, erst löschen. Aufgaben lassen sich in der App bearbeiten, daher ist „Ersetzen“ in v1 nicht nötig |
| 6 | Validierung / Fehlerverhalten | Siehe Abschnitt 3. Bei Fehlern wird das **gesamte Paket abgelehnt**, nichts wird gespeichert; Fehlerliste vollständig (nicht nur der erste Fehler) |
| 7 | SQL-Dialekt von `datenbank.sql` und Musterlösungen | **Entschieden 2026-12-17:** Pakete kommen im **MySQL-Dialekt** (Vorgabe). Die App läuft auf SQLite mit MySQL-Kompatibilitätsschicht (`plan.md` 3.1a): `datenbank.sql` wird beim Import umgewandelt bzw. mit Meldung abgelehnt (Abschnitt 4), MySQL-Funktionen in Musterlösungen und Abfragen werden nachgebaut. Bekannte Ungenauigkeiten (z. B. Ganzzahldivision) sind in Kauf genommen |

## 3. Validierungsregeln (Empfehlung)

Reihenfolge, alles wird gesammelt gemeldet:

1. **ZIP:** lesbar, Pflichtdateien vorhanden, keine unzulässigen Pfade, Größenlimit
2. **`er_diagramm.png`:** PNG-Signatur gültig (nicht nur die Endung)
3. **`beschreibung.txt`:** UTF-8, nicht leer
4. **`aufgaben.txt`:**
   - UTF-8, Blockstruktur gültig (`##` … `##`, Felder durch `#` getrennt), jeder Block hat genau 5 Felder
   - `Nr` ist ganzzahlig, eindeutig und mindestens 1
   - Themenbereich nicht leer (freier Text, kein fester Satz an Themen)
   - Anzahl der Aufgaben und Aufgaben pro Thema sind frei (entschieden 2026-12-17)
   - Aufgabe, Hilfestellung und Musterlösung nicht leer
   - Fehlermeldungen nennen die Blocknummer (und, soweit möglich, die Zeile)
5. **`datenbank.sql`:** MySQL-Eigenheiten werden zuerst umgewandelt bzw. abgelehnt (Abschnitt 4); danach wird das Skript in einer **temporären** Datenbank ausgeführt; Fehler bei Ausführung = Ablehnung (mit Zeilenangabe, soweit möglich)
6. **Musterlösungen:** jede wird gegen die temporäre DB ausgeführt; Syntaxfehler/Laufzeitfehler = Ablehnung; leeres Ergebnis = Warnung (kein Fehler)

Erst wenn alles besteht, wird das Paket dauerhaft gespeichert (atomar: temporär aufbauen, dann verschieben).

## 4. Hinweise für die Kundendoku

Die Anleitung in der App (`/guide`) deckt Paketaufbau, Blockformat, SQLite-Stolperfallen und das Packen unter Windows bereits ab. Noch zu ergänzen bzw. abzugleichen:

- Beispielpaket als Download mitliefern
- Typische Fehler mit Meldungstext und Behebung auflisten
- Hinweis: Eine Zeile, die nur aus `#` oder `##` besteht, darf in keinem Feldtext vorkommen
- Hinweis zum SQL-Dialekt: Pakete dürfen im **MySQL-Dialekt** geschrieben sein (`plan.md` 3.1a). Der Import wandelt folgende MySQL-Eigenheiten automatisch um (alles vor dem ersten `CREATE TABLE` wird durch `PRAGMA foreign_keys = ON;` und `DROP TABLE IF EXISTS` ersetzt):
  - `INT AUTO_INCREMENT` (auch mit getrenntem `PRIMARY KEY (...)`) → `INTEGER PRIMARY KEY AUTOINCREMENT`
  - `UNIQUE KEY name (...)` → `UNIQUE (...)`; Tabellenoptionen wie `ENGINE=InnoDB` entfallen
  - `INSERT IGNORE` → `INSERT OR IGNORE`
  - Texte in doppelten Anführungszeichen (`"abc"`) → `'abc'`, wo ein Wert erwartet wird (nach `VALUES`, `IN (`, `DEFAULT`, `=`, `LIKE`, …)
  - Abgelehnt mit Fehlermeldung: `DELIMITER`, `CREATE PROCEDURE/FUNCTION/EVENT`, `ENUM`, `ALTER TABLE ... ADD CONSTRAINT/FOREIGN KEY`
  - Nicht umgewandelt (führt zu einem Fehler oder anderem Verhalten): MySQL-Funktionen wie `NOW()`, `CONCAT`, `IF`, `DATE_ADD`; lose Typen (`YEAR`, `TINYINT(1)`, `DATETIME`); `LIKE`/Sortierung unterscheidet bei Nicht-ASCII-Zeichen Groß-/Kleinschreibung; `1/2` ergibt 0
- Datensicherung: Datenordner kopieren (Pfad je Betriebssystem angeben)

## 5. Offen

- Menschliche Entscheidung zu allen Empfehlungen in Abschnitt 2 (die Frage „genau 25“ ist entschieden: kein festes Limit)
- Freigabe durch den Kunden, bevor Implementierung und Inhaltserstellung starten
