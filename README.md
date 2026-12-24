# HSMCFGComparer

Grafische Oberfläche für den [CFGComparer](https://github.com/HOME-programming-pub/CfgComparer): Die Desktop-Anwendung vergleicht einen selbst gezeichneten Programmablaufplan (PAP) mit dem Kontrollflussgraphen, den GCC aus einem C-Programm erzeugt, und zeigt Bewertung und Abweichungen verständlich an.

Entstanden als Prototyp der Bachelorarbeit „Eine interaktive grafische Benutzeroberfläche für die automatische Bewertung von Programmieraufgaben“ an der Hochschule Merseburg. Zielgruppe sind Studierende des Grundlagenmoduls Programmierung ohne Erfahrung mit der Kommandozeile.

## Funktionen

- C-Programme laden, bearbeiten und speichern (mit Syntaxhervorhebung)
- PAPs grafisch zeichnen, laden und speichern, kompatibel zu draw.io
- PAP und C-Programm vergleichen: Punktzahl, deutsche Meldungen und rote Markierung abweichender Elemente
- Vergleichsparameter einstellen, z. B. Kosten für fehlende Knoten und Kanten
- Rückgängig/Wiederherstellen im Code- und PAP-Editor

## Voraussetzungen

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- GCC, z. B. über [MSYS2](https://www.msys2.org/); `gcc.exe` muss über die `PATH`-Variable erreichbar sein

Prüfen:

```powershell
dotnet --version
gcc --version
```

## Bauen und Starten

Die Vergleichsbibliothek CfgCompLib ist nicht in diesem Repository enthalten. Sie stammt aus dem [CFGComparer](https://github.com/HOME-programming-pub/CfgComparer) und muss in dieser Ordnerstruktur liegen:

```text
Arbeitsordner/
├─ CfgComparer/
└─ Prototyp/
   └─ HSMCFGComparer/
```

Beide Repositories klonen, bauen und starten:

```powershell
mkdir Arbeitsordner
cd Arbeitsordner
git clone https://github.com/HOME-programming-pub/CfgComparer.git
git clone https://github.com/ericliberwirth-ai/HSMCFGComparer.git Prototyp/HSMCFGComparer
cd Prototyp/HSMCFGComparer
dotnet build
dotnet run --project src/HSMCFGComparer
```

Liegt der CFGComparer woanders, müssen die Pfade in beiden `.csproj`-Dateien (Anwendung und Tests) angepasst werden.

Zum Ausprobieren enthält der CFGComparer unter `CFG_Comparer/inputs` das Programm `ggt.c` und den PAP `FlowChart_Drawio.xml`.

## Bedienung

1. C-Programm öffnen oder im Code-Editor schreiben.
2. PAP zeichnen: Elemente über die Palette einfügen, durch Ziehen am blau hervorgehobenen Rand verbinden, Text im Textfeld unten ändern.
3. **Vergleich starten** klicken oder `F5` drücken.
4. Rot markierte Elemente korrigieren und erneut vergleichen.

| Kürzel | Aktion |
|---|---|
| `F5` | Vergleich starten |
| `Strg+N` / `Strg+O` / `Strg+S` | Projekt neu / öffnen / speichern |
| `Strg+Z` / `Strg+Y` | Rückgängig / Wiederherstellen |
| `Entf` | Auswahl löschen |
| `Strg+Plus` / `Strg+Minus` / `Strg+0` | Zoom größer / kleiner / zurücksetzen |
| Mausrad | Zoomen im PAP-Editor |
| Rechte Maustaste ziehen | Zeichenfläche verschieben |
| Linke Maustaste auf freier Fläche ziehen | Mehrere Elemente auswählen |
| Doppelklick auf ein Element | Text bearbeiten |

### Dateiformate

| Datei | Inhalt |
|---|---|
| `*.proj` | Projektdatei (JSON) mit Verweisen auf C-Datei und PAP |
| `*.c` | C-Programm |
| `*.drawio`, `*.xml` | PAP; gespeichert wird als `*.drawio` |

## Architektur

C# mit Avalonia, umgesetzt nach MVVM (CommunityToolkit.Mvvm):

| Schicht | Aufgabe |
|---|---|
| `Views` | Darstellung, keine Fachlogik |
| `ViewModels` | Zustand und Befehle der Oberfläche, Undo/Redo |
| `Services` | Dateien, draw.io-Format, Einstellungen, Vergleich |
| `Models` | Projekt, PAP, Parameter, Ergebnis |

Ablauf eines Vergleichs: Der PAP wird in einen Graphen umgewandelt, GCC liefert den Kontrollflussgraphen des C-Programms, und CfgCompLib berechnet daraus Abweichungen und Punktzahl.

## Tests

```powershell
dotnet test
```

Die xUnit-Tests decken unter anderem das draw.io-Format, Undo/Redo, die Graphumwandlung, die Parameter und den Vergleich ab. Die Vergleichstests benötigen GCC und werden sonst übersprungen.

## Bekannte Grenzen

- Form und Kantenbeschriftung („ja“/„nein“) fließen nicht in die Bewertung ein, nur Text und Verbindungen.
- Die Compiler-Optimierung wird nur angezeigt und ist in der Oberfläche nicht änderbar.
- Der [LimitCSolver](https://github.com/HOME-programming-pub/LimitCSolver) ist nicht integriert; die Integration wurde nur konzeptionell geprüft.

## Fehlerbehebung

| Problem | Lösung |
|---|---|
| „GCC nicht gefunden“ | GCC installieren, `PATH` ergänzen, Anwendung neu starten |
| „Kompilierfehler“ | Compilerausgabe im Ergebnisbereich prüfen und C-Code korrigieren |
| Build findet `CfgCompLib.csproj` nicht | Ordnerstruktur unter „Bauen und Starten“ prüfen |

## Autor und Grundlagen

Eric Lieberwirth, Hochschule Merseburg, 2026. Die Implementierung entstand mit KI-Unterstützung (Claude).

Der Vergleich basiert auf: Sören Taube, *Automatischer Abgleich und Bewertung von Programmablaufplänen*, Hochschule Merseburg, 2025, [DOI 10.25673/118224](https://dx.doi.org/10.25673/118224). Der CFGComparer steht unter der [GPL-3.0](https://github.com/HOME-programming-pub/CfgComparer/blob/main/LICENSE).
## Lizenz

Copyright (C) 2026 Eric Lieberwirth. Dieses Projekt steht unter der [GPL-3.0](LICENSE).
