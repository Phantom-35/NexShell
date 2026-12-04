# NexShell 0.10.9 · Glas, Interaktion und Fenstervorschau

Stand 4. Dezember 2026. Island First und Dock Second gelten fort.

Die korrigierte Beta 0.10.10 ersetzt 0.10.9 Beta 1. Ein zusätzlicher Test auf dem Windows-Desktop deckte einen eingefrorenen Schalter-Transform in der WPF-Vorlage auf. Der neue Regressionstest benutzt das tatsächlich ausgelieferte Template. [Prüfprotokoll](TESTING.md#01010--korrigierter-wpf-schalter)

## Island-Material

Die installierte 0.10.8 zeigte im kompakten Betrieb eine braune, weich gezeichnete Kante über einem normalen Anwendungsfenster. Der frühere neutrale Prototyp hatte eine konsistente Texturquelle. Im Produkt wurde eine kleine verzerrte Kopie des Wallpapers über den aktuell sichtbaren Desktop gezeichnet. Über fremden Fenstern weichen beide Bilder ab. Beim Größenwechsel wurde das vorherige Bitmap bis zum Abschluss der asynchronen Abtastung weiter skaliert.

Die Island nutzt jetzt einen neutralen, analytischen Verlauf mit schmaler Lichtkante und mausabhängiger Randreflexion. Kompaktglas lässt mehr vom aktuellen Hintergrund durch. Die normale Detailansicht hat eine ruhigere Inhaltsfläche, der Player verwendet eine eigene Dichte und behält echtes Cover, Blur, Fade, Coverwechsel und Seeking. Deckendes Schwarz bleibt als unabhängige Materialwahl erhalten. Eigene Farben wirken als leichte Tönung. Der bestehende Deckkraftregler wirkt innerhalb einer für Lesbarkeit begrenzten Skala. WPF animiert die Materialstopps bei Zustandswechseln. Reduzierte Bewegung verwendet statische Werte.

Der sichtbare Desktop wirkt in Echtzeit durch das Glas. Live-Blur und physikalische Brechung anderer Fenster bleiben offen. Die Island benötigt keine zusätzlichen Bitmaps und liest keine Desktop-Pixel. Das Dock behält sein bisheriges Glas mit Wallpaper-Textur. [WWDC · Meet Liquid Glass](https://developer.apple.com/videos/play/wwdc2025/219/) · [Microsoft HostBackdrop](https://learn.microsoft.com/en-us/uwp/api/windows.ui.composition.compositor.createhostbackdropbrush) · [Rendering-Versuche](RENDERING_RESEARCH.md)

## Gemeinsame Interaktion und Audit

| Prüfbereich | Befund und Korrektur |
| --- | --- |
| Schnellaktionen, Modulnavigation, Player, Widgets, Weltuhr, Kalender, Fokus, Gaming, Phone Connect, Datenschutz, Streaming, Dateiablage, Notizen, Aufgaben und Zwischenablage | Die gemeinsame Glyphen-Vorlage dimmte bisher lediglich beim Drücken. Sie animiert jetzt Licht, Skalierung und Nachgeben am Inhalt. Der unsichtbare Hit-Test bleibt stabil. Das Ende einer Animation übernimmt immer den aktuellen Zustand. Tastaturfokus bleibt sichtbar, reduzierte Bewegung lässt Farben und Deckkraft sofort reagieren. |
| Island-Kopf und Settings-Schalter | Der Kopf hatte nur Tastaturfokus als Reaktion. Hover und Druck sind jetzt sichtbar. Die gemeinsamen Settings-Schalter reagieren im gedrückten Zustand am Daumen und kennzeichnen gesperrte Steuerelemente. |
| Dock, Launcher, Gruppenauswahl, Kontextaktionen und Tooltips | Die Dock-Magnification verwendet weiter feste Slots. Die Fensterauswahl und ihre Nebenaktionen verwenden freistehende Zeilen. Hover-Titel bleiben für nicht laufende Pins und als Fallback. |
| Settings Center, Ersteinrichtung, Update, Fehler und Bestätigungen | Flache Zeilen behalten ihre Semantik. Bewusst hervorgehobene Bestätigungen, Update-Aktionen und Fehlerzustände bleiben erkennbar. Prüfung im Quellcode, praktische Settings-Prüfung mit isoliertem Profil. |

Der Quellcode-Audit erfasst die genannten Oberflächen. Eingabe-, Last- und Hardwarevarianten sind separate praktische Abnahmepunkte. Ein Screenshot einer Einzelkomponente ersetzt keinen Blick auf den echten Desktop. [Apple HIG · Motion](https://developer.apple.com/design/human-interface-guidelines/motion) · [Designsystem](DESIGN_SYSTEM.md)

## Control Center

Das Raster der Startseite bleibt. Detailseiten haben Rücknavigation, kompakte Abschnittsüberschriften, ruhige Gerätelisten und externe Windows-Aktionen mit eigenem Symbol. Funk und unterstützte Bedienungshilfen zeigen echte Schalter. Der angezeigte Zustand bleibt während einer Anfrage bei der letzten Windows-Bestätigung. Ein deaktivierter, fehlender, mehrdeutiger oder gesperrter Adapter bleibt klar gekennzeichnet.

Bluetooth listet gemeldete Verbindungen und bereits gekoppelte Geräte getrennt. Nur eindeutige Windows-Kategoriemetadaten werden für typspezifische Icons verwendet. Kopplung, Trennen einzelner Profile und Akkustände bleiben bei Windows. WLAN-Abfragen sind ausdrücklich ausgelöst und können Standortzugriff benötigen. Vorhandene Windows-WLAN-Profile erlauben Verbindungsaktionen. Die Audioseite markiert den echten Standardausgang. Die Standardgerätewahl bleibt bei Windows. Helligkeit und verfügbare Energiestatus behalten ihre Hardwaregrenzen. Flugzeugmodus und Nachtmodus verlinken auf die jeweilige Windows-Steuerung. [Capability-Matrix](NATIVE_CONTROL_CENTER.md) · [Geräteinformationen](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/device-information-properties) · [Radio-Zustand](https://learn.microsoft.com/en-us/uwp/api/windows.devices.radios.radio.setstateasync)

## Dock-Vorschau

Opt-in unter Smart Dock → Live-Fenstervorschauen beim Zeigen. Laufende Fenster erscheinen nach kurzem Hover nebeneinander, mit höchstens fünf Plätzen entsprechend der Arbeitsfläche. Ein kurzer Zeigerkorridor zwischen Dock und Vorschau verhindert versehentliches Schließen. Die Fensterliste aller Fenster bleibt per normalem Klick auf eine Gruppe erreichbar. Klick auf eine Vorschau aktiviert oder restauriert genau dieses Fenster. Das Schließen sendet die gewöhnliche Windows-Schließanfrage mit den Bestätigungen der fremden Anwendung.

DWM erfordert ein eigenes Top-Level-Ziel. Der technische Host gehört dem Dock und ist passiv, ohne Taskleisten- oder Alt-Tab-Eintrag vorgesehen. Der Produktpfad verwendet DwmRegisterThumbnail, korrigiert das Seitenverhältnis und ruft DwmUnregisterThumbnail auf. Kein Screenshot, keine Übertragung und keine Speicherung des Fensterinhalts. Fehlt bei der Registrierung ein Bild, bleibt ein klar gekennzeichneter, bedienbarer Fallback. Minimierte und von Windows als geschützt erkennbare Quellen erhalten Titel statt eines Livebilds. Einzelne Treiber oder geschützte Oberflächen können auch bei erfolgreicher DWM-Registrierung verdeckt sein. Die Anwendung liest dessen Inhalt nicht zur Erkennung.

Der Host und seine Links enden bei Escape, äußerem Klick, verlorenem Vordergrund, Verlassen, Fensteränderung, geöffnetem Dock-Panel, Dragging, Monitor-/DPI-Wechsel, Modulstopp oder Beenden. Lediglich sichtbare Vorschauen halten DWM-Beziehungen. [Microsoft DWM-Vorschauen](https://learn.microsoft.com/en-us/windows/win32/dwm/thumbnail-ovw)

## Abnahme

Die installierte 0.10.8 und der gebaute 0.10.9-Stand wurden im Windows-Settings-Center mit jeweils eigenem Testprofil geöffnet. Die kompakte und erweiterte 0.10.9-Island waren im Desktop-Screenshot sichtbar. Der braune Wallpaper-Effekt der 0.10.8 war im gleichen Fensteraufbau sichtbar. Reale Funkumschaltungen, geschützte Videos und die vollständige visuelle Matrix über mehrere Monitore und DPI bleiben offen. Windows-Lautstärke, Wallpaper, Funk- und Geräteeinstellungen wurden bei diesen Vergleichen beibehalten.

Der native DWM-Test auf demselben Windows-Desktop verwendete den Produkt-Host mit drei neutralen WPF-Fenstern. Zwei Vorschauen zeigten unabhängig die Quellfarbe. Ein Wechsel von Orange auf Grün wurde live sichtbar. Ein minimiertes Fenster blieb als beschrifteter Fallback erhalten. Beim Öffnen blieb die aktive Anwendung im Vordergrund. Nach dem Schließen waren die beiden Registrierungen und der technische HWND freigegeben. Der Test betraf den Host. Der komplette Zeiger- und Fokuspfad mit Drittanwendungen bleibt in der manuellen Matrix.
