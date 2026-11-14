# Vision: Vollautomatische Küchenzeile

Dieser Ordner beschreibt das langfristige Ziel des Projekts und die Entscheidungen, die dafür getroffen wurden. Er ist für Menschen und für KI-Assistenten gedacht, die den Kontext hinter dem Code brauchen.

## Ziel
Eine Küchenzeile mit Förderbändern und Stationen, die Gerichte automatisch zubereitet. Die Software in diesem Repo (Module Inventory und Kitchen) verwaltet Vorräte und Rezepte und soll später die Zubereitung steuern.

## Dateien
- [automation-principles.md](automation-principles.md): Was die Hardware realistisch kann und welche Gerichte daher zuerst sinnvoll sind.
- [mvp-scope.md](mvp-scope.md): Welche Rezepte und Lebensmittel für das MVP gelten.
- [data-strategy.md](data-strategy.md): Seed-Daten, Demo-Daten, Herkunft von Daten und externe Quellen.

## Status und Verlässlichkeit
- Die Einschätzungen entstanden in einer Planungsunterhaltung. Sie sind allgemeine Ingenieursabwägungen und **nicht** gegen konkrete Hardware geprüft.
- Das Hardwarekonzept (Stationen, Behälterformat, Budget) ist hier nicht festgehalten. Wer es kennt, soll es in `automation-principles.md` ergänzen.
- Vieles unter "Entscheidungen" ist beschlossen, aber noch nicht umgesetzt. Der Code ist die Wahrheit, wenn er abweicht.

## Arbeitsweise
Dies ist ein Lernprojekt. Der Autor schreibt den C#-Code selbst. Siehe `CLAUDE.md` im Repo-Root.
