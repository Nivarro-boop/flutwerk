# Flutwerk

Städtebau zwischen Ebbe und Flut: Straßen, Bahn und U-Bahn, Deiche, Versorgung und eine Stadt, die mit den Gezeiten lebt. Gebaut mit Unity 6 (HDRP).

## Herunterladen

Die fertigen Versionen liegen unter [Releases](../../releases/latest):

| System | Datei |
|---|---|
| Windows 10/11 | `Flutwerk-Windows-Setup.exe` |
| Mac mit M-Chip (M1 und neuer) | `Flutwerk-Mac-AppleChip-M.dmg` |
| Mac mit Intel-Prozessor | `Flutwerk-Mac-Intel.dmg` |

**Windows:** Setup starten. Meldet sich SmartScreen, auf „Weitere Informationen“ und dann „Trotzdem ausführen“ klicken. Das Programm ist nicht kostenpflichtig signiert.

**Mac (ab macOS 12):** DMG öffnen und Flutwerk in „Programme“ ziehen. Beim ersten Start blockiert macOS das Spiel, weil es nicht bei Apple beglaubigt ist. Dann unter Systemeinstellungen → Datenschutz & Sicherheit auf „Dennoch öffnen“ klicken.

Spielstände gelten nur auf dem Computer, auf dem sie entstanden sind.

## Aus dem Quellcode bauen

Benötigt Unity 6000.7.1f1 unter Windows, für die Mac-Version zusätzlich das Modul „Mac Build Support (Mono)“.

```powershell
CityBuilder\Tools\Unity.ps1 -Action Release   # Windows, landet in Flutwerk\
CityBuilder\Tools\Unity.ps1 -Action Mac       # beide Mac-Versionen, landen in CityBuilder\Builds\
CityBuilder\Tools\Unity.ps1 -Action EditMode  # Tests
```

Setup und DMGs erzeugt der Ablauf `.github/workflows/pakete.yml` aus diesen Dateien.

Die Schriften Barlow und Barlow Condensed stehen unter der SIL Open Font License (`CityBuilder/Assets/Game/Resources/Fonts/OFL.txt`).
