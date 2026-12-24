HSMCFGComparer

Grafische Oberfläche für den CFGComparer: Die Desktop-Anwendung vergleicht einen selbst gezeichneten Programmablaufplan (PAP) mit dem Kontrollflussgraphen, den GCC aus einem C-Programm erzeugt, und zeigt Bewertung und Abweichungen verständlich an.

Entstanden als Prototyp der Bachelorarbeit „Eine interaktive grafische Benutzeroberfläche für die automatische Bewertung von Programmieraufgaben“ an der Hochschule Merseburg. Zielgruppe sind Studierende des Grundlagenmoduls Programmierung ohne Erfahrung mit der Kommandozeile.

Funktionen

• C-Programme laden, bearbeiten und speichern (mit Syntaxhervorhebung)
• PAPs grafisch zeichnen, laden und speichern, kompatibel zu draw.io
• PAP und C-Programm vergleichen: Punktzahl, deutsche Meldungen und rote Markierung abweichender Elemente
• Vergleichsparameter einstellen, z. B. Kosten für fehlende Knoten und Kanten
• Rückgängig/Wiederherstellen im Code- und PAP-Editor

Voraussetzungen

• Windows
• .NET 10 SDK
• GCC, z. B. über MSYS2; gcc.exe muss über die PATH-Variable erreichbar sein

Prüfen:

dotnet --version
gcc --version

Bauen und Starten

Im Ordner der Projektmappe (.sln):

dotnet build

Danach die erzeugte .exe aus ihrem Ausgabeverzeichnis (bin\Debug\net10.0) starten. Die Vergleichsbibliothek CfgCompLib liest CfgCompLibConfig.json und den Ordner validation/ aus dem Arbeitsverzeichnis.

CfgCompLib ist per ProjectReference eingebunden. Ihr Quellcode muss daher an dem in der .csproj angegebenen Pfad liegen.

Bedienung

1. C-Programm öffnen oder im Code-Editor schreiben.
2. PAP zeichnen: Elemente über die Palette einfügen, an den Ankerpunkten verbinden, Text im Textfeld unten ändern.
3. Vergleich starten klicken oder F5 drücken.
4. Rot markierte Elemente korrigieren und erneut vergleichen.
Kürzel 	Aktion
F5 	Vergleich starten
Strg+N / Strg+O / Strg+S 	Projekt neu / öffnen / speichern
Strg+Z / Strg+Y 	Rückgängig / Wiederherstellen
Entf 	Auswahl löschen
Strg+Plus / Strg+Minus / Strg+0 	Zoom größer / kleiner / zurücksetzen

Dateiformate

Datei 	Inhalt
*.proj 	Projektdatei (JSON) mit Verweisen auf C-Datei und PAP
*.c 	C-Programm
*.drawio, *.xml 	PAP; gespeichert wird als *.drawio

Architektur

C# mit Avalonia, umgesetzt nach MVVM (CommunityToolkit.Mvvm):

Schicht 	Aufgabe
Views 	Darstellung, keine Fachlogik
ViewModels 	Zustand und Befehle der Oberfläche, Undo/Redo
Services 	Dateien, draw.io-Format, Einstellungen, Vergleich
Models 	Projekt, PAP, Parameter, Ergebnis

Ablauf eines Vergleichs: Der PAP wird in einen Graphen umgewandelt, GCC liefert den Kontrollflussgraphen des C-Programms, und CfgCompLib berechnet daraus Abweichungen und Punktzahl.

Tests

dotnet test

Die xUnit-Tests decken unter anderem das draw.io-Format, Undo/Redo, die Graphumwandlung und den Vergleich ab. Der Abgleich mit dem Kommandozeilentool benötigt GCC und wird sonst übersprungen.

Bekannte Grenzen

• Form und Kantenbeschriftung („ja“/„nein“) fließen nicht in die Bewertung ein, nur Text und Verbindungen.
• Die Compiler-Optimierung wird nur angezeigt und ist in der Oberfläche nicht änderbar.
• Der LimitCSolver ist nicht integriert; die Integration wurde nur konzeptionell geprüft.

Fehlerbehebung

Problem 	Lösung
„GCC nicht gefunden“ 	GCC installieren, PATH ergänzen, Anwendung neu starten
„Kompilierfehler“ 	Compilerausgabe im Ergebnisbereich prüfen und C-Code korrigieren
Konfiguration wird nicht gefunden 	Anwendung aus dem Ausgabeverzeichnis starten

Autor und Grundlagen

Eric Lieberwirth, Hochschule Merseburg, 2026. Die Implementierung entstand mit KI-Unterstützung (Claude).

Der Vergleich basiert auf: Sören Taube, Automatischer Abgleich und Bewertung von Programmablaufplänen, Hochschule Merseburg, 2025, DOI 10.25673/118224.
