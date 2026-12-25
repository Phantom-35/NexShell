---
aliases:
  - Gaming und Performance
  - Phase 8
---

# Gaming und Performance · Phase 8

Seit 25. Dezember 2026 startet die Kachel **Zocken** Apps, Playlist und PC-Einstellungen. Diese Notiz beschreibt die Messwerte. [Modi](MODES.md)

0.13.0 fügt Arbeitsprofile mit expliziten Startaktionen hinzu. Vollbilderkennung bleibt passiv und reagiert stabiler auf kurze Fokuswechsel. Die erweiterte Gaming-Aktivität nutzt echte Messwerte und vorhandene Performance-Quellen. [Profile und Prüfgrenzen](PRODUCT_ACCEPTANCE_0.13.0.md)

Stand 2026-12-02. Die lokale Vorschau 0.8.0 ergänzt passives Monitoring innerhalb der vorhandenen Dynamic Island. Kompaktmodus, Detailansicht, Verlauf, Anwendungsauswahl und Messsitzung verwenden denselben WPF-Host. Das Dock und seine Magnification behalten die bisherige Darstellung und Fensterverwaltung.

## Bedienung

1. Im **Settings Center → Produktivität → Gaming und Performance** das Performance-Monitoring oder den Gaming-Modus aktivieren.
2. **Performance** in der erweiterten Island öffnet die Hardwareansicht. Sie zeigt CPU, GPU, RAM, dedizierten und gemeinsam genutzten GPU-Speicher und tatsächlich verfügbare NVIDIA-Sensoren. Unter **Hardware-Details** stehen Prozessauslastung und -speicher, logische CPU-Einheiten, GPU-Takt und weitere verfügbare Messwerte. Auf Systemen mit mehreren Adaptern kann dort die Anzeige fest zugeordnet werden.
3. Der Modus **Zocken** zeigt, sofern **Messwerte beim Zocken anzeigen** eingeschaltet ist, bis zu drei ausgewählte Werte. Standard sind FPS, GPU und VRAM. Die erweiterte Gaming-Ansicht erscheint beim Betreten. **Zurück zu Medien** öffnet die bisherige Medienoberfläche. Beim Verlassen beginnt der Kollaps sofort. Unbekannte Werte erscheinen als Strich.
4. Über **Als Spiel merken** lässt sich das Vordergrundprogramm in die Liste für die Automatik aufnehmen. In den Einstellungen können einzelne Einträge entfernt werden. Alternativ reagiert die Automatik auf Fenster, die den Zielmonitor bedecken. Maximierte Fenster mit Titelleiste zählen nicht als Vollbild. Die Erkennung klassifiziert Fenstergeometrie und bestätigte Prozessnamen, keine Spielebibliotheken oder Herstellerkonten.
5. **Messung starten** sammelt lokal eine begrenzte Hardware- und Frametime-Zusammenfassung im Arbeitsspeicher. **Messung beenden** zeigt Dauer, Ziel, durchschnittliche CPU-/GPU-Last, RAM-/VRAM-Maxima und bestätigte Framewerte. Ein Wechsel des Zielprozesses beendet die laufende Sitzung. Es bleibt höchstens eine abgeschlossene Zusammenfassung erhalten. Drei konfigurierbare globale Aktionen gibt es in der bestehenden Konflikterkennung. Sie haben keine voreingestellte Tastenkombination.

**Gaming bei Vollbild** übernimmt standardmäßig die allgemeine Island-Regel. Bei **Gaming-Island einblenden** darf die vorhandene passive Island sichtbar bleiben. **Zweiten Monitor bevorzugen** verwendet einen anderen angeschlossenen Bildschirm, wenn das Spiel den gewählten Bildschirm einnimmt. Bei fehlendem Zweitmonitor gilt die normale Vollbildregel. Die Anwendung erzwingt keine Darstellung über exklusivem Vollbild oder geschützten Oberflächen.

## Frame-Quelle einrichten

Wähle unter **Performance-Quellen und Verlauf → PresentMon auswählen** die offizielle x64-Konsolen-EXE aus dem Release **2.6.0**. Die App startet eine isolierte Kopie der anhand ihrer SHA-256-Prüfsumme verifizierten Datei. Sie verarbeitet die Konsolenausgabe im Speicher. NexShell lädt die EXE nicht selbst und verändert weder Gruppenmitgliedschaft noch Prozessrechte. Wenn Windows ETW verweigert, funktionieren die Hardwaremessungen weiter und die Frame-Ansicht bleibt unverfügbar. [PresentMon 2.6.0](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.0) · [Quellen und Formeln](HARDWARE_MONITORING.md)

Seit 0.9.0 bietet **Performance-Quellen und Verlauf → FPS-Datenquelle** die Optionen Automatisch, PresentMon und RTSS. RTSS braucht eine bereits laufende, für das Spiel konfigurierte Installation. Die automatische Auswahl verwendet belastbare PresentMon-Daten, ansonsten frische RTSS-Werte für denselben aktiven Prozess. Ohne aktuelle Quelle bleibt FPS unbekannt. [RTSS-Grenzen](HARDWARE_MONITORING.md#rtss-ab-090)

## Prioritäten und Grenzen

Gaming überlagert keine aktive Notiz, Datei-Drop-Zone oder Phone-Connect-Bestätigung. Ein normaler Hardwaremesswert ändert weder Position noch Fokus. Fokus-Timer und Phone-Status bleiben im Kopf erreichbar. Temporäre Hinweise verwenden die bestehende zentrale Priorisierung. Die RAM- und VRAM-Hinweise sind optional, beginnen nach acht Sekunden anhaltendem Druck und haben getrennte Erholungsgrenzen sowie mindestens 90 Sekunden Pause zwischen Wiederholungen. Die Grenzwerte sind Richtwerte. Es gibt keine Warnung allein aus einer nicht verfügbaren Temperatur.

Es entstehen keine weiteren Modulfenster, Taskleisten- oder Alt-Tab-Einträge. Reguläre Modulinteraktionen bleiben in der Island. App- und Fensterfunktionen bleiben im Dock. Die Phone-Connect-Abnahme für reale Geräte bleibt unabhängig auf der Roadmap. [Tests und Messungen](TESTING.md#phase-8--gaming-und-performance) · [Projektspezifikation](PRODUCT_SPEC.md)
