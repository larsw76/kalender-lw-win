# Jahreskalender (Windows Desktop)

Vollbild-Jahresübersichtskalender (Jan–Dez auf einer Seite) für Windows 10/11.
Einzeilige .exe — keine Installation nötig, .NET Framework ist ab Werk vorhanden.

## Starten
`Jahreskalender.exe` starten (Doppelklick). Die App startet im Vollbild und
speichert automatisch nach `%APPDATA%\Jahreskalender\kalender.json`.

## Bedienung
- **Jahr wechseln:** Pfeil-Buttons oben links (oder Strg+← / Strg+→)
- **Darkmode:** Mond/Sonne-Button oben rechts
- **Import/Export:** Download/Upload-Buttons (CSV, UTF-8: `Datum;Titel`,
  Trenner ; , oder Tab, Formate z. B. `24.12.2026`, `2026-12-24`;
  Bereiche `1.3.27-10.3.27;Titel` füllen alle Tage des Bereichs und zeichnen
  eine Farblinie — `...;Urlaub` stattdessen als pink gepunktete Urlaubslinie)
- **Termin eintragen:** in eine Zellenzeile klicken, tippen, Enter — wird automatisch gespeichert
- **Überlanger Eintrag:** wird abgeschnitten, kleiner Pfeil `›` rechts öffnet ein Modal zum Lesen/Schreiben
- **Rechtsklick auf Zeile:** Farbwahl (Palette), „Ende wählen“ (Kalender für das Enddatum
  der farbigen Randmarkierung), „reihe löschen“
- **KW-Zahl:** nur bei Montagen (pink, unten links)
- **Feiertage:** rotes 3-Buchstaben-Kürzel vor dem zweiten Feldinhalt
  (NEU, KAR, OST, MAI, HIM, PFI, EIN, REF, WEI, ZWE); der 2. Inhalt rückt dahinter
- **Terminlinien:** überlagern sich mehrere farbige Linien im selben Feld,
  mergen sie zu einer gepunkteten Linie (2px-Segmente, Farben rotieren)
- **Urlaub/Markierung:** 1× Links­klick auf Tageszahl = Start, nochmals auf zweite
  Tageszahl = Ende → pink gepunktete Linie; 2× Linksklick auf dieselbe Tageszahl =
  Ein-Tages-Markierung; Doppel-Rechtsklick auf die Start-Tageszahl löscht sie
- **Schließen:** ×-Button oder Esc

## Selbst bauen (optional)
```
dotnet publish -c Release -o out
```
(.NET SDK 8, `EnableWindowsTargeting` ist im Projekt gesetzt; Ziel: .NET Framework 4.7.2)
