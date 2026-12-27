# Installing the app on a phone

For a new phone, or for a newer version of the app. The app needs Android 13 or later.
Menu names are from a Polish Samsung phone and can differ a little between versions.

Updating keeps all settings, so for an update do only parts 1, 2, 3 and 6.

## 1. Build the app

In PowerShell, in the `trash-scheduler` folder:

```powershell
dotnet build src/TrashScheduler.Mobile/TrashScheduler.Mobile.csproj -c Release -f net11.0-android
```

It must end with `Build succeeded`.

The signing key and its password are in the folder `trash-scheduler-key` in your Windows user folder.
**Without this key the phone refuses updates.** If the folder is missing, restore it from the backup before building.

On a new PC, first install Visual Studio with the workload ".NET Multi-platform App UI development".

## 2. Prepare the phone

1. **Allow USB debugging**, once per phone:
   1. Open Ustawienia → Informacje o telefonie → Informacje o oprogramowaniu.
   2. Tap "Numer kompilacji" seven times and enter your PIN.
   3. Go back to Ustawienia → Opcje programisty and turn on "Debugowanie USB".
2. **Turn off Automatyczna blokada (Auto Blocker)**, if the phone has it: Ustawienia → Bezpieczeństwo i prywatność → Automatyczna blokada.
   It blocks commands sent over USB. Samsung phones have it from One UI 6, often already turned on.
3. **Connect the phone** to the PC and unlock it. Choose file transfer if the phone asks what USB is for.
4. **Accept the question** "Zezwolić na debugowanie USB?" on the phone.

## 3. Install

Run these in the same PowerShell window, in the `trash-scheduler` folder.

```powershell
$adb = "${env:ProgramFiles(x86)}\Android\android-sdk\platform-tools\adb.exe"
```

```powershell
& $adb devices
```

The list must show one line ending with `device`. If it doesn't:

| You see | Do this |
|---|---|
| nothing under "List of devices attached" | Use another cable. Many cables only charge. |
| `unauthorized` | Unlock the phone and accept the question about USB debugging. |
| `offline` | Unplug the cable and connect it again. |

```powershell
& $adb install -r src/TrashScheduler.Mobile/bin/Release/net11.0-android/pl.trashscheduler.mobile-Signed.apk
```

It must end with `Success`.

If it says `INSTALL_FAILED_UPDATE_INCOMPATIBLE`, the installed app was signed with a different key.
Find the right key. Only if it is lost for good, uninstall the app from the phone and set it up again.

## 4. Set up the app

1. Open **Odpady Reda**. With no area chosen, it opens "Ustawienia" by itself.
2. Pick your "Rejon", or type the street and house number and tap "Znajdź rejon".
   "Brak wyników" means that the city's list is unclear for this address. Pick the area by hand.
3. Choose the reminder day and time, the waste types and the colours. Tap **Zapisz**.
4. The page "Telefon" opens if a phone setting is missing. Tap "Otwórz ustawienie" under each ✘ until every line shows ✔:

| Line | Why |
|---|---|
| Powiadomienia | Without it no reminder can be shown. |
| Bateria bez ograniczeń | Stops the phone from putting the app to sleep. |
| Bez wstrzymywania nieużywanej aplikacji | Android switches off apps that are not opened for a few months. In the app's information, turn off "Zarządzaj aplikacją, gdy nieużywana". |

Optional:

- **Widget:** hold a finger on an empty part of the home screen → Widżety → Odpady Reda → "Najbliższy odbiór".
- **City website check:** Ustawienia → "Sprawdzanie strony" → "Włącz sprawdzanie". Compare the listed posts with the app's data, then confirm.

## 5. Check that reminders work

1. Go to Ustawienia → "Telefon i diagnostyka".
2. "Dane testowe" must be **off**. While it is on, the app shows made-up collections.
3. Tap "Testowe przypomnienie za minutę", turn the screen off and wait for the notification.
4. "Następne przypomnienie" must show the right day and time.

## 6. Finish

1. Open the app once and check the next collection on the main screen.
2. Turn "Debugowanie USB" off and "Automatyczna blokada" back on.
3. Unplug the phone.

## Installing for other people

During 2027 Google is extending a new rule to all countries: installing an app whose developer is not registered will need extra steps on the phone.
Google says that [installing over USB as described here stays allowed](https://developer.android.com/developer-verification/guides/faq).
So for other people, install the app over USB instead of sending them the APK file.
