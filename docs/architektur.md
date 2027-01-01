# Architektur

## Entscheidungen

**Zwei Dienste.** Das .NET-Backend verantwortet Zustand, Zugriff und Zustellung. Der Python-Agent ist zustandslos und nutzt NumPy. So lässt sich der Agent getrennt testen und skalieren.

**Erst speichern, dann veröffentlichen.** Jeder Schritt wird gespeichert, bevor er an Clients geht. Statuswechsel und letzter Schritt landen in derselben Transaktion.

**Lückenloser Stream.** Der SSE-Endpunkt abonniert zuerst den Event-Bus und liest dann die gespeicherten Schritte. Doppelte Schritte erkennt er an der laufenden Nummer. Nach einem Abbruch setzt `Last-Event-ID` den Stream fort.

**Langsame Clients bremsen nichts.** Jeder Abonnent hat einen begrenzten Puffer. Läuft er voll, wird nur dieser Client getrennt und kann neu verbinden.

**Neustart ohne Verlust.** Offene Untersuchungen werden beim Start erneut eingereiht und von vorn ausgeführt.

**Informationsgewinn statt fester Reihenfolge.** Das Verfahren ist nachvollziehbar, deterministisch und ohne Sprachmodell nutzbar. Die Wahrscheinlichkeiten in `domain.py` sind fachliche Schätzwerte und nicht auf die Auswertung abgestimmt.

**Oberfläche und API aus einer Quelle.** Docker baut die Vue-App und ASP.NET Core liefert sie aus. Dadurch ist keine CORS-Freigabe nötig. In der Entwicklung leitet Vite `/api` weiter.

**`fetch` statt `EventSource`.** `EventSource` kann keinen API-Schlüssel im Header senden. Das Frontend liest den Stream deshalb selbst und verbindet sich mit `Last-Event-ID` neu.

**Handlungsempfehlungen nur aus der Wissensbasis.** Ein Sprachmodell formuliert keine Anweisungen für Arbeiten an Maschinen.

## Sicherheit

| Risiko | Maßnahme |
|---|---|
| Unbefugter Zugriff | API-Schlüssel, außerhalb der Entwicklung startet die API nicht ohne ihn |
| Überlastung | Rate Limit je IP, begrenzte Parallelität |
| Prompt Injection in der Störungsmeldung | Modell darf nur aus offenen Signalen wählen |
| Pfadmanipulation über die Maschinenkennung | Strenges Muster in beiden Diensten |
| XSS in der Oberfläche | Vue maskiert alle Ausgaben, `v-html` wird nicht verwendet |
| Falsche Diagnose | Schwelle für „nicht eindeutig“, Freigabe durch Fachpersonal |

## Bekannte Grenzen

- SQLite und der Event-Bus im Prozess erlauben genau eine API-Instanz. Für mehrere wären PostgreSQL und ein Broker nötig.
- Ein gemeinsamer API-Schlüssel ersetzt keine Benutzerverwaltung. Er liegt im `sessionStorage` des Browsers.
- Das Modell nimmt einen einzelnen Fehler und unabhängige Signale an. Mehrere gleichzeitige Fehler erkennt es nicht zuverlässig.
- Hinter einem Reverse Proxy sieht das Rate Limit nur dessen IP, solange weitergeleitete Header nicht konfiguriert sind.
- Das Datenbankschema wird beim ersten Start angelegt. Migrationen fehlen.
- Die Kubernetes-Dateien wurden nicht in einem Cluster getestet.
