# Datenschutz und Mikrofon

**Glas, seit 0.36.0.** NexShell liest von Haus aus laufend die Fenster unter sichtbaren Glasflächen, damit das Glas sie brechen kann. Die Bilder bleiben auf dem PC und werden nie gespeichert, protokolliert oder gesendet. Fenster mit Aufnahmeschutz werden nicht gelesen. Ausschalten: **Einstellungen → Design → Glas zeigt, was wirklich darunter liegt**. [Sicherheit](SECURITY.md)

Stand 2. Dezember 2026. **Produktivität → Datenschutz und Streaming** aktiviert die Funktionen einzeln. **Privat** öffnet die Ansicht der Dynamic Island. Der Schalter für die Mikrofonsteuerung aktiviert standardmäßig **Ctrl + Alt + M** über die vorhandene Registrierung und Konflikterkennung. Das Kürzel lässt sich umbelegen. Schema 10 ergänzt die Standardbelegung um den neuen, zunächst inaktiven Befehl.

Das Mikrofon steuert über Core Audio den jeweils aktuellen Windows-Standardaufnahme-Endpunkt für die Multimedia-Rolle. Der Adapter verwendet dieselben COM-Bindings wie die Wiedergabelaustärke, mit eigenem Datenfluss. Geräte- und Stummschaltänderungen kommen per Core-Audio-Benachrichtigung; vor einer Nutzeraktion wird das Standardgerät erneut aufgelöst. Die Steuerung öffnet keinen Audiostream. Vorhandene Stummschaltung, Hardware-Mute und OBS-Quellen bezeichnen unterschiedliche Zustände. Die Wiedergabelautstärke bleibt davon unabhängig.

## Sichtbare Quellen

| Anzeige | Verlässliche Grundlage |
| --- | --- |
| Windows-Mikrofon stumm / nicht stumm | `IAudioEndpointVolume.GetMute` für den gewählten Windows-Endpunkt. Ein offener Endpunkt kann verwendet werden oder unbenutzt sein. |
| Kamera aktiv | NexShells eigene, ausdrücklich gestartete lokale Vorschau. |
| OBS-Aufnahme, Pause, Replay oder Stream | Status aus einer lokal authentifizierten OBS-Sitzung. OBS meldet Ausgabeaktivität. Ob die Szene Display Capture, Game Capture oder andere Quellen enthält, bleibt offen. |
| Fremde Mikrofon-, Kamera- und Bildschirmaufnahme | Allgemeiner Status unbekannt. Windows-Zugriffsverläufe beschreiben vergangene Zugriffe und sind für eine globale Echtzeitanzeige ungeeignet. Die Umsetzung liest keine internen Consent-Registry-Werte. |

Ein Mikrofonkürzel erzeugt einen kurzen Hinweis über die bestehende Island-Priorisierung. Eine geöffnete Eingabe, Datei-Drop und sicherheitsrelevante Phone-Connect-Hinweise behalten Vorrang. Der optionale permanente Indikator erscheint nur bei verifiziert stummem Windows-Endpunkt. [Core Audio](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudioendpointvolume-setmute) · [Windows-Datenschutz](https://learn.microsoft.com/en-us/windows/security/privacy/)

## Webcam

Die **Kamera**-Seite listet WinRT-Videoaufnahmegeräte. Erst **Vorschau starten** öffnet das ausgewählte Gerät für reines Video in `SharedReadOnly`. Eine verspätete Kameraöffnung wird beim Verlassen verworfen. Ein begrenzter BGRA-Puffer und ein wiederverwendeter WPF-Backbuffer zeigen bis zu etwa sieben Vorschauaktualisierungen pro Sekunde. Die Vorschau erhält das Quellseitenverhältnis und kann horizontal gespiegelt werden. Sie schreibt weder Fotos noch Video. Frames werden weder an OBS noch an Phone Connect weitergegeben.

Stopp, Gerätewechsel, Ansichtswechsel, Einklappen, Datei-Drop, Modulstopp, Sitzungssperre, Standby, Prozessende und Geräteverlust stoppen die Vorschau. Beim Stoppen werden Timer und Bildquelle sofort entfernt. Ein Zeitlimit begrenzt Start und Rückbau. Andere Apps können das Gerät belegen oder Windows kann die Aufnahme verweigern. Fehler lassen die restliche Island bedienbar. [WinRT MediaFrameReader](https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader) · [Windows-Kameraberechtigung](https://learn.microsoft.com/en-us/windows/apps/develop/camera/camera-privacy-setting)

[Streaming](STREAMING.md) · [Windows-Abnahme](TESTING.md#phase-9--privacy-und-streaming)
