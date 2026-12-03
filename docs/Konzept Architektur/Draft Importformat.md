# Draft – Spezifikation Importformat „Trainingsdatenbank“

Stand: 2026-11-26 · Status: **Entwurf**. Das Format von `aufgaben.txt` wurde vom Kunden geändert (Blockformat mit `##`/`#` statt `###TRENN###`); dieser Stand ersetzt die Fassung vom 2026-10-22. Abschnitt 1 ist Kundenvorgabe (wörtlich bzw. sinngemäß). Alles mit „Empfehlung“ ist **noch nicht entschieden**.

Referenzen für das aktuelle Format: die fünf Pakete in `src/SqlTrainer.App/Datenbanken/` und die Anleitung in der App (`src/SqlTrainer.UI/Pages/Guide.razor`, Seite `/guide`).

## 1. Kundenvorgabe

Eine komplette Trainingsdatenbank wird als ZIP hochgeladen:

```
Name_der_Datenbank.zip
├── beschreibung.txt   Beschreibung der DB und des Szenarios
├── er_diagramm.png    ER-Diagramm als PNG
├── datenbank.sql      SQL-Skript: Tabellen erstellen + Beispieldaten einfügen
└── aufgaben.txt       25 Aufgaben inkl. Hilfestellungen und Musterlösungen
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

| Feld | Inhalt |
|---|---|
| Nr | Fortlaufende Nummer von 1 bis 25, jede Nummer nur einmal |
| Themenbereich | Einer der fünf Themen-Keys (siehe unten) |
| Aufgabe | Aufgabenstellung, die die Lernenden sehen |
| Hilfestellung | Tipp, der bei Bedarf angezeigt wird; darf nicht leer sein |
| Musterlösung | Eine `SELECT`-Abfrage, die gegen `datenbank.sql` fehlerfrei läuft |

Aufgabe, Hilfestellung und Musterlösung stehen jeweils in **einer Zeile**. Keine Zeile in einem Feld darf nur aus `#`-Zeichen bestehen.

25 Aufgaben, je fünf aus: `SELECT`, `AGGREGAT`, `JOIN`, `GRUPPIERUNG`, `SUBSELECT`.

Das Importpaket enthält damit auch die Aufgaben (löst die Unklarheit im Kundenauftrag-PDF).

Beobachtet in den fünf mitgelieferten Paketen: 325 Zeilen = 25 Blöcke × 13 Zeilen, Zeilenenden CRLF, UTF-8 ohne BOM, kein Text außerhalb der Blöcke.

### Mapping Themen-Keys → Anzeigenamen

| Key in `aufgaben.txt` | Anzeige in der App (Bezeichnung im Auftrag) |
|---|---|
| `SELECT` | SELECT |
| `AGGREGAT` | Aggregatfunktionen |
| `JOIN` | JOIN |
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
| 7 | SQL-Dialekt von `datenbank.sql` | **Entschieden: SQLite** (`plan.md` 3.1). Dem Kunden vor Beginn der Inhaltserstellung mitteilen |

## 3. Validierungsregeln (Empfehlung)

Reihenfolge, alles wird gesammelt gemeldet:

1. **ZIP:** lesbar, Pflichtdateien vorhanden, keine unzulässigen Pfade, Größenlimit
2. **`er_diagramm.png`:** PNG-Signatur gültig (nicht nur die Endung)
3. **`beschreibung.txt`:** UTF-8, nicht leer
4. **`aufgaben.txt`:**
   - UTF-8, Blockstruktur gültig (`##` … `##`, Felder durch `#` getrennt), jeder Block hat genau 5 Felder
   - `Nr` ist ganzzahlig, eindeutig und liegt zwischen 1 und 25
   - Themen-Key ist einer der 5 gültigen (unabhängig von Groß-/Kleinschreibung)
   - genau 25 Aufgaben, genau 5 pro Thema
   - Aufgabe, Hilfestellung und Musterlösung nicht leer
   - Fehlermeldungen nennen die Blocknummer (und, soweit möglich, die Zeile)
5. **`datenbank.sql`:** wird in einer **temporären** Datenbank ausgeführt; Fehler bei Ausführung = Ablehnung (mit Zeilenangabe, soweit möglich)
6. **Musterlösungen:** jede wird gegen die temporäre DB ausgeführt; Syntaxfehler/Laufzeitfehler = Ablehnung; leeres Ergebnis = Warnung (kein Fehler)

Erst wenn alles besteht, wird das Paket dauerhaft gespeichert (atomar: temporär aufbauen, dann verschieben).

## 4. Hinweise für die Kundendoku

Die Anleitung in der App (`/guide`) deckt Paketaufbau, Blockformat, SQLite-Stolperfallen und das Packen unter Windows bereits ab. Noch zu ergänzen bzw. abzugleichen:

- Beispielpaket als Download mitliefern
- Typische Fehler mit Meldungstext und Behebung auflisten
- Datensicherung: Datenordner kopieren (Pfad je Betriebssystem angeben)

## 5. Offen

- Menschliche Entscheidung zu allen Empfehlungen in Abschnitt 2 (inkl. „genau 25“ als harte Grenze)
- Freigabe durch den Kunden, bevor Implementierung und Inhaltserstellung starten
