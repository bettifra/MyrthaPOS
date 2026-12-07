# MyrthaPOS — Beta 0.7 | Archivio POS

Applicazione Windows portable C#/.NET 10 per la generazione del POS con Microsoft Word desktop. Base: Beta 0.6 FIX 6 (layout adattabile, calendario, validazione, griglie, logo, riepiloghi).

## Aggiornamento

Sostituire `MyrthaPOS/Program.cs`, `Model.cs`, `WordEngine.cs`, `MyrthaPOS.csproj`; aggiungere `MyrthaPOS/PosArchive.cs`; aggiornare `README.md`, `LEGGIMI.txt` e `.github/workflows/build.yml`. Nuova compilazione Actions sul branch main. Scaricare `MyrthaPOS-Beta-0.7-portable-win-x64`. Non caricare mai modelli o dati aziendali su GitHub.

## Archivio locale

- La prima generazione riuscita assegna al cantiere un identificativo permanente e una cartella numerata dentro POS_generati. Il nome della cartella resta invariato nelle revisioni successive, anche se cambia il nome del cantiere.
- Ogni revisione conserva Word, dati JSON (fotografia dei dati utilizzati e storico revisioni) e indice `cantiere.json`. La prima revisione proposta è 01, data odierna, descrizione Prima emissione. Sono ammessi numeri da 0 a 999999, normalizzati a minimo due cifre.
- Archivio POS: ricerca, elenco cantieri, Word dell'ultima o di una qualsiasi revisione, caricamento dei dati, apertura cartelle. Caricare una revisione propone il numero successivo alla più alta già registrata e la data odierna, con descrizione obbligatoria da compilare.
- Le revisioni si aggiungono soltanto dopo generazione riuscita; numeri duplicati o inferiori sono bloccati. Una cartella temporanea evita di esporre un POS incompleto. Non rimuovere o rinominare i file JSON a mano. In caso di interruzione fisica della USB durante la scrittura possono restare file non registrati: non eliminarli senza backup e verifica.
- `Dati/archivio.json` è la bozza corrente; `Dati/rubriche_generali.json` mantiene separati i cataloghi. Nel recupero si conservano i dati selezionati della revisione storica e si aggiungono le voci correnti non selezionate. Per le voci omonime già utilizzate prevale il valore storico. Le modifiche esplicite alle rubriche si propagano al catalogo. Il nuovo cantiere riparte dalle rubriche generali mantenendo le selezioni compatibili.
- I vecchi Word senza file dati restano accessibili dalla cartella POS_generati, ma non sono ricostruibili automaticamente. La Beta 0.7 non conserva ancora versioni dei DOCX delle schede, del modello o del logo: usare i documenti locali correnti e verificare ogni revisione. Modifiche manuali ai Word non vengono importate.

## Modello Word richiesto (solo locale)

In copertina sostituire `REV.01` con `REV.[[REV_NUM]]`. La data esistente resta `[[DATA]]`. `[[REV_DESC]]` può essere usato altrove per la descrizione corrente, se desiderato.

Nella tabella Revisioni del documento, lasciare intestazioni e otto righe dati (o altro numero di righe vuote). Nella prima riga dati: `Rev.[[STORICO_REV_NUM]]` | `[[STORICO_REV_DATA]]` | `[[STORICO_REV_DESC]]`. Tutte le successive righe devono essere vuote. Il motore ricostruisce lo storico in ordine crescente, conserva le righe libere e aggiunge righe quando occorre. Senza i segnaposto richiesti, la generazione si interrompe con un messaggio.

## Collaudo

Sorgenti non compilati in questo ambiente; la compilazione Windows e il comportamento COM Word devono essere verificati. Provare su copia della chiavetta con dati di test, generando revisioni 01, 02 e 03 e una sequenza oltre 08. Verificare che i Word precedenti e i rispettivi JSON restino invariati, che la tabella riporti le date e descrizioni corrette, che la copertina indichi la revisione corrente e che l'archivio recuperi le selezioni. Provare duplicato, interruzione per modello non conforme, cambio cantiere, ripristino bozza e aggiunta di un lavoratore tra le revisioni. Verificare il contenuto del POS prima dell'uso.
