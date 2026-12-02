# Livechat-Integrationen

Stand 2. Dezember 2026. Twitch und YouTube sind getrennte Opt-ins. Unter **Chat-Zugang für diese Sitzung** werden Ziel und ein zulässiges, lesendes OAuth-Zugriffstoken einer eigenen autorisierten Anwendung eingegeben. Es gibt keinen eingebauten OAuth-Registrierungsdienst und keine mitgelieferten App-Secrets. Die Live-Verbindungen sind ohne freigegebene Konten und Projekte noch nicht praktisch abgenommen.

| Plattform | Voraussetzung | Abruf |
| --- | --- | --- |
| Twitch | Kanal-Login und User Access Token mit `user:read:chat`. Der Nutzer muss die registrierte Twitch-Anwendung rechtmäßig autorisiert haben. | Offizielle Tokenvalidierung, Helix-Kanalauflösung und EventSub WebSocket mit `channel.chat.message`. Tokenverfall oder Widerruf trennt. Eine Sitzung endet spätestens vor der stündlichen erneuten Prüfpflicht. Für einen erneuten Abruf validiert NexShell den Token wieder. |
| YouTube | Video-ID eines laufenden, sichtbaren Streams mit aktiviertem Livechat. Autorisierter OAuth-Zugriff mit `youtube.readonly` aus einem eigenen Projekt mit YouTube Data API. | Offizielle `videos.list`-Auflösung und `liveChatMessages.list` unter Beachtung des Serverintervalls, mindestens zehn Sekunden. Maximal 300 Seitenabrufe pro Verbindung. Erschöpfte Quoten und beendete Chats stoppen den Abruf. |

Verbindungen starten auf ausdrückliche Aktion im Panel. Die Ansicht zeigt Plaintext, ohne Medienabruf, Inhalte als Befehle, Link-Autostart, Schreiben oder Moderation. Pro Beschriftung gelten Längen- und Unicode-Grenzen, inklusive Filterung von Steuerzeichen und bidi-Übersteuerung. Sie zeigt maximal 60 Einträge, der Hintergrundkanal puffert höchstens 96. Du kannst Scrollen pausieren, die Sitzung trennen oder das Token vergessen. Ansichtswechsel und Deaktivierung beenden den Abruf. Tokens und Nachrichten bleiben im Arbeitsspeicher. Es gelten weiterhin Plattformregeln, Kontoberechtigungen und Sichtbarkeitsbeschränkungen.

[Twitch EventSub](https://dev.twitch.tv/docs/eventsub/handling-websocket-events/) · [Twitch Tokenvalidierung](https://dev.twitch.tv/docs/authentication/validate-tokens/) · [YouTube LiveChatMessages](https://developers.google.com/youtube/data/live/reference/rest/v3/liveChatMessages/list)
