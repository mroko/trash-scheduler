# Updating the schedule

- **New schedule** (usually once a year): part A
- **A few days change** (for example around holidays): part B
- **Practice** without affecting reminders: part C

Phones download published data by themselves, once a day and when the app is opened. The app does not have to be reinstalled.

Run all commands in PowerShell, in the `trash-scheduler` folder. Start with:

```powershell
git pull
```

## When to do it

- The app shows "Kończy się harmonogram" 14 days and 3 days before the data ends.
- The app reports a change on the city's website, if you turned that check on.
- Otherwise, look at the city's [schedule](https://miasto.reda.pl/harmonogram-odpadow/) and [waste news](https://miasto.reda.pl/category/informacja-o-odpadach/) in the second half of December.

## A. New schedule

### 1. Save the files

Save the city's PDF in `data/sources`, and the Excel file too if there is one. With both, the program checks one against the other.
Keep the old files, so that the past months stay in the calendar.

If the city published only pictures, the program can't read them. Type the days as in part B, step 2.
That works only for dates inside a period that was already published.

### 2. Try it

```powershell
dotnet run --project src/TrashScheduler.Parser -- build
```

This changes nothing on the phones. Check that:

- there is no line starting with `ERROR`
- every area shows the new period, up to the last day of the new schedule
- the number of days is similar in both years. In 2026 it was between 98 and 125 for areas 1-6, and 273 for multi-family buildings.
- you understand every warning. These are normal: hidden months skipped, images skipped, "Bezowa", "Potokowa".

If there is an error, see [Errors](#errors). The program never guesses, so it stops at anything it does not know.

### 3. Publish

```powershell
dotnet run --project src/TrashScheduler.Parser -- publish
```

Read the list of changes. Only the new period should change. Type `yes` to publish.
It must end with `Published.` Git's warnings about `LF` and `CRLF` are harmless.

### 4. Check on the phone

1. Wait 5 minutes, because GitHub may give out the old file until then.
2. In the app, open Ustawienia → "Telefon i diagnostyka" and tap "Pobierz teraz". "Harmonogram pobrany" must show the current time.
3. Compare three months in the app's calendar with the city's calendar for your area.
4. If you use the website check, open "Sprawdzanie strony" and tap "Sprawdzone".

If you get the notification "Sprawdź swój rejon", your address is no longer clear in the new street list. Choose the area again in Ustawienia.

## B. A few days change

### 1. Find the days

Changes are written in `data/overrides.json`. Each entry **replaces one day of one area completely**.
A collection that moves needs two entries: the old day becomes empty, and the new day gets the full list of types.
If something else is already collected on the new day, list that too.

### 2. Write the entries

Put them between the `[` and `]`, below the comments. This example moves a collection from 23 to 28 December:

```json
{ "area": "5", "date": "2026-12-23", "types": [], "note": "Moved to 28 December", "source": "https://miasto.reda.pl/..." },
{ "area": "5", "date": "2026-12-28", "types": ["plastic"], "note": "Moved from 23 December", "source": "https://miasto.reda.pl/..." },
```

- `area`: `1` to `6`, or `multi` for multi-family buildings (Zabudowa wielorodzinna)
- `date`: year-month-day
- `note`: required. `source` is optional.
- `types`: any of these, separated by commas, such as `["mixed", "bio"]`

| Write | Waste |
|---|---|
| `mixed` | Zmieszane |
| `bio` | Bio z kuchni |
| `green` | Odpady zielone |
| `paper` | Makulatura |
| `plastic` | Plastik |
| `glass` | Szkło |
| `ashes` | Popioły |
| `large` | Gabaryty |

### 3. Try, publish, check

Follow part A from step 2. The list of changes must show exactly the days you typed.

### 4. Clean up later

Entries can stay as long as their year's files are in `data/sources`. If you delete old files, delete their entries too.

## C. Practice

This publishes a made-up collection on a day that has already passed, so no reminder or widget is affected. It takes about 15 minutes.

1. In the app's calendar, find a past day in your area with no collection, in a month that has data.
2. Add an entry for it to `data/overrides.json`. Change the area and date to yours:

   ```json
   { "area": "5", "date": "2026-12-06", "types": ["glass"], "note": "Practice" },
   ```

3. Do part A, steps 2 and 3. The list of changes must show only that day: `nothing -> Szkło`.
4. Do part A, step 4, points 1 and 2. The day must now show glass in the app's calendar.
5. Delete the entry, publish again and check that the day is empty again.

## Errors

| Message | Do this |
|---|---|
| `Contradicting schedules` | Two files say different things about the same month. If the city replaced a schedule, delete the older file. Months that were only in it will disappear from the calendar. If only a few days differ, keep one file and type the differences as in part B. |
| `looks like a rule with house numbers that street-rules.json does not know` | The city changed the description of a street that is split by house numbers. In `data/street-rules.json`, copy the existing rule for that street. In the copy, paste the city's new text exactly and correct the numbers. Keep the old rule too, because the older files still use it. |
| `the colour ... is not in the legend`, `is under ... but it is ...`, `expected days` | The city changed the layout or made a mistake. If there is both a PDF and an Excel file, try with only one of them. Otherwise the program has to be adapted. |
| `no text found. It is probably a scanned image` | The program can't read this PDF. Ask the city for the original file, or see part A, step 1. |
| `the date is outside the published schedule` | No file in `data/sources` covers that date. Check the year, or import the schedule first. |
| `listed twice` | Join the two entries for that day into one. |
| Any other message about `overrides.json` | There is a typing mistake. `LineNumber` counts from 0, so add 1. Check the commas, the date and the type names. |
| `"git push" failed` | The data was saved on this PC, but **the phones will not get it**, and publishing again only says "Nothing changed". Run the two commands below. |

```powershell
git pull --rebase
```

```powershell
git push
```

**"has no single match in TERYT"** is a warning, not an error. It means a new street or a different spelling, and the city's spelling is used.
For a new street, download the ULIC file (urzędowy, CSV) from [TERYT](https://eteryt.stat.gov.pl/eTeryt/rejestr_teryt/udostepnianie_danych/baza_teryt/uzytkownicy_indywidualni/pobieranie/pliki_pelne.aspx), unpack it outside this folder and run:

```powershell
dotnet run --project src/TrashScheduler.Parser -- teryt "C:\path\to\ULIC.csv"
```

If the name is only spelled differently, add it to `aliases` in `data/street-rules.json`: `"City's spelling": "TERYT name"`.
