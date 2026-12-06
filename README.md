# Myrtha POS — Beta 0.2

Progetto separato da PoolPOS: porting del generatore Excel interno su applicazione Windows portable C#/.NET 10, Windows Forms. Riproduce gli otto fogli originali e usa Microsoft Word desktop attraverso COM, come il VBA originale. Non richiede Excel durante l'utilizzo.

- `Model.cs`: archivio locale, importazione Open XML degli otto fogli Excel, percorsi relativi.
- `Program.cs`: interfaccia a schede, selezioni, rubriche, salvataggio e controlli.
- `WordEngine.cs`: sostituzione segnaposto, righe e tabelle dinamiche, elenchi, inserimento schede, formattazione e sommario.
- `.github/workflows/build.yml`: compilazione Windows x64 self-contained e pacchetto portable.

I sorgenti non contengono il workbook, i modelli o le schede aziendali. Copiarli esclusivamente nel pacchetto locale autorizzato. Vedi `LEGGIMI.txt`.

Stato: codice non compilato in questo ambiente; motore COM da verificare in Word desktop. Non usare il risultato come POS definitivo senza verifica.

Novita 0.2: interfaccia piu leggibile, tab distanziati con titoli senza underscore, righe anagrafica piu alte, controllo automatico dei documenti durante Genera POS Word. Model.cs e WordEngine.cs invariati.
