---

**26. Dezember 2026 · für 0.24.0.** Sperren und Standby beenden einen Modus nicht mehr. Er endet durch die Person, das Ende des erkannten Spiels oder das Programmende. Vorher kostete jede kurze Pause den laufenden Modus. Neu bewerten, falls Standby Lautstärke oder Dock in falschem Zustand hinterlässt.
aliases:
  - Modi
  - Arbeitsprofile
---

# Modi: Fokus und Zocken

Stand 25. Dezember 2026, ab 0.17.0.

Ein Modus erledigt mehrere Handgriffe auf einmal und nimmt seine Änderungen am Ende zurück. Vorher änderte der Gaming-Modus im Wesentlichen nur Farbe und Anzeige der Island.

## Bedienung

Die Startansicht der Island zeigt für jeden Modus eine Kachel. Der erste Klick öffnet die Einrichtung, danach startet der Klick den Modus. Das Reglersymbol der Kachel öffnet die Einrichtung erneut. Eigene Profile und seltene Optionen stehen unter **Einstellungen → Modi & Profile**.

| Schritt | Start | Ende |
| --- | --- | --- |
| Apps | öffnet bis zu acht gewählte Apps, zum Beispiel Discord | schließt sie auf Wunsch, nur wenn der Modus sie geöffnet hat |
| Musik | öffnet die Playlist in Spotify und startet sie | pausiert, wenn der Modus sie gestartet hat |
| Lautstärke | stellt den gewählten Wert ein | stellt den alten Wert wieder her, falls ihn niemand geändert hat |
| Andere Fenster | minimiert sie | holt genau diese zurück, ohne den Fokus zu nehmen |
| Dock | blendet es aus | blendet es wieder ein |
| Timer | startet den Fokus-Timer | beendet den eigenen Timer |

Die laufende Ansicht hakt nur ab, was Windows oder die Mediensitzung bestätigt hat. Was nicht klappt, steht dort als „ging nicht“.

**Von selbst starten, wenn ein Spiel läuft** ist standardmäßig aus. NexShell vergleicht dafür den Programmpfad des Vordergrundfensters mit bekannten Spieleordnern (`GameLibrary`) und der Liste „Als Spiel merken“. Store-Starter und Werkzeuge zählen nicht als Spiel.

## Spotify

Spotify dokumentiert für `spotify:playlist:<ID>` das Öffnen, aber keinen Start der Wiedergabe. NexShell öffnet deshalb die Playlist und drückt im Spotify-Fenster den sichtbaren Wiedergabeknopf über Windows UI Automation. Als gestartet gilt sie erst, wenn die Windows-Mediensitzung „Spielt“ meldet.

- Gelesen werden Titel der Seite und Beschriftung der Knöpfe, erst nach dem Start eines Modus mit Playlist. Es gibt keine Anmeldung, keinen Schlüssel und keine Bildschirmaufnahme.
- Die Seite nennt ihre ID nicht. `PlaylistPage` erkennt sie am geänderten Titel, am gespeicherten Namen oder daran, dass sie vier Sekunden unverändert bleibt.
- Ändert Spotify seine Oberfläche, kann der Knopf unauffindbar werden. Die Playlist ist dann offen und der Schritt nicht abgehakt.

**Alternativen.** Die Spotify Web API braucht eine registrierte App und eine Anmeldung. Eine simulierte Leertaste würde das falsche Fenster treffen können. **Neu bewerten,** sobald Spotify einen dokumentierten Startbefehl anbietet.

## Grenzen

- „Nicht stören“ von Windows lässt sich nicht über eine dokumentierte Schnittstelle schalten. „Ruhige Hinweise“ betrifft nur NexShell.
- Bei exklusivem Vollbild kann der Start von Apps das Spiel in den Hintergrund bringen.

## Prüfung

Lokal, Windows-Build 26300, Spotify-Desktop-App:

- `--desktop-mode <Playlist-ID>` startet eine echte öffentliche Playlist, setzt Lautstärke und Dock, beendet den Modus und vergleicht den alten Zustand. Bestanden mit laufendem und mit zuvor beendetem Spotify. Der Test ist kurz hörbar und wird von Hand gestartet.
- `--desktop-tidy` minimiert zwei neutrale Fenster und holt sie ohne Fokuswechsel zurück. Bestanden.
- Kernprüfungen decken Links, Grenzen, geliehene Lautstärke, Seitenerkennung und Spieleordner ab.
- Offen: automatischer Start mit einem echten Spiel, Öffnen und Schließen von Discord im installierten Build.
