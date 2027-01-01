# Auswertung

2000 simulierte Fälle, 250 je Klasse, Seed 7. Erzeugt mit `python -m fault_agent.evaluation`.

> Simulator und Diagnosemodell beruhen auf denselben fachlichen Annahmen über Fehlerbilder. Die Zahlen zeigen, dass das Verfahren bei Rauschen, schwachen Fehlern und irreführenden Meldungen funktioniert. Sie sagen nichts über die Trefferquote an echten Maschinen aus.

## Vergleich

| Verfahren | Richtig (95-%-Intervall) | Falsch | Nicht eindeutig | Geprüfte Signale |
|---|---:|---:|---:|---:|
| Agent (Informationsgewinn) | 88.3 % (86.8 bis 89.6) | 4.7 % | 7.0 % | 4.29 von 7 |
| Alle Signale prüfen | 88.3 % (86.8 bis 89.6) | 4.5 % | 7.2 % | 7.00 von 7 |
| Nur Störungstext | 47.2 % (45.1 bis 49.4) | 52.8 % | – | 0 |

## Wenn die Annahmen nicht stimmen

Derselbe Versuch mit einer Abweichung je Fall: Entweder fehlt ein typisches Merkmal des Fehlers, oder ein unbeteiligtes Signal ist aus anderem Grund um 30 % verschoben.

| Abweichung | Fälle | Richtig (95-%-Intervall) | Falsch | Nicht eindeutig |
|---|---:|---:|---:|---:|
| Merkmal fehlt | 762 | 59.3 % (55.8 bis 62.8) | 12.2 % | 28.5 % |
| Fremdes Signal gestört | 1238 | 71.1 % (68.5 bis 73.5) | 10.9 % | 18.0 % |

## Nach Fehlerstärke

| Stärke | Fälle | Richtig |
|---|---:|---:|
| 0.15 bis 0.40 | 367 | 61.0 % |
| 0.40 bis 0.70 | 517 | 95.6 % |
| 0.70 bis 1.20 | 866 | 99.2 % |

## Nach Fehlerklasse

| Klasse | Richtig | Häufigste Verwechslung |
|---|---:|---|
| Kein Fehler in den Messdaten erkennbar | 75.6 % | – |
| Lagerverschleiß | 90.0 % | Kein Fehler in den Messdaten erkennbar (7×) |
| Ausfall der Schmierung | 90.8 % | Kein Fehler in den Messdaten erkennbar (6×) |
| Leckage im Hydrauliksystem | 93.2 % | Kein Fehler in den Messdaten erkennbar (13×) |
| Kavitation der Hydraulikpumpe | 72.4 % | Kein Fehler in den Messdaten erkennbar (44×) |
| Mechanische Überlast des Antriebs | 92.0 % | Kein Fehler in den Messdaten erkennbar (9×) |
| Ausfall der Ölkühlung | 98.4 % | Kein Fehler in den Messdaten erkennbar (4×) |
| Defekter Schwingungssensor | 94.0 % | Kein Fehler in den Messdaten erkennbar (9×) |

## Kalibrierung

Eine angegebene Sicherheit von 90 % sollte in etwa 90 % der Fälle stimmen.

| Angegebene Sicherheit | Fälle | Tatsächlich richtig |
|---|---:|---:|
| 70% bis 90% | 387 | 76.0 % |
| 90% bis 97% | 285 | 100.0 % |
| 97% bis 100% | 1188 | 99.9 % |
