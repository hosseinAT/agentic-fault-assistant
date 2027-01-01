# Leistung

Gemessen mit `scripts/load_test.py`: je 200 vollständige Untersuchungen vom Melden bis zum Bericht, Agent, API und Lastgenerator auf derselben Maschine mit 4 CPU-Kernen, Docker Compose, Rate Limit angehoben, simulierte Messdaten.

| Gleichzeitig | Abgeschlossen | Pro Sekunde | Median | 95. Perzentil | Maximum |
|---:|---:|---:|---:|---:|---:|
| 1 | 200 / 200 | 98,2 | 10 ms | 14 ms | 30 ms |
| 10 | 200 / 200 | 107,2 | 53 ms | 215 ms | 1.249 ms |
| 50 | 200 / 200 | 90,7 | 435 ms | 792 ms | 1.652 ms |

Mehr Gleichzeitigkeit erhöht den Durchsatz nicht, sondern die Wartezeit. Höchstens vier Untersuchungen laufen parallel (`Worker__Parallelism`), und SQLite erlaubt nur einen Schreibzugriff zur selben Zeit. Welcher der beiden Punkte zuerst bremst, wurde nicht getrennt gemessen.

Es ist ein einzelner Lauf je Zeile. Mit echten Datenquellen bestimmt vor allem deren Antwortzeit die Dauer.

```bash
RATE_LIMIT=100000 API_KEY=mein-schluessel docker compose -f deploy/docker/compose.yaml up --build --detach --wait
```

```bash
API_KEY=mein-schluessel python3 scripts/load_test.py http://localhost:8080 200 10
```
