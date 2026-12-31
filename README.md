# VFW Post Manager

Desktop application for a local VFW post. Records stay on this computer in a SQLite database. Officers, staff, and canteen managers can each have a login.

Windows uses the original WPF app. Linux and Mac use a separate desktop build with the same screens, records, and HTTPS web UI.

## Download

Get the latest files from the [GitHub releases](https://github.com/dievus/VFWMembershipManager/releases) page:

- **Windows installer:** `VFW-Post-Manager-Setup.exe`
- **Windows portable:** `PostManager.exe`
- **Ubuntu or Debian:** `vfw-post-manager_1.5.7_amd64.deb`
- **Apple Silicon Mac:** `VFW-Post-Manager-osx-arm64.dmg` or `VFW-Post-Manager-osx-arm64.zip`
- **Intel Mac:** `VFW-Post-Manager-osx-x64.dmg` or `VFW-Post-Manager-osx-x64.zip`

These builds are self-contained. The computer does not need a separate .NET install. Existing records stay on that computer.

### Windows

Run `VFW-Post-Manager-Setup.exe` to install the app, or download `PostManager.exe` and run it. If Windows SmartScreen asks, choose More info, then Run anyway.

### Ubuntu or Debian

```bash
sudo apt install ./vfw-post-manager_1.5.7_amd64.deb
```

The app then appears as VFW Post Manager. The Linux desktop needs the usual X11 libraries, including `libx11-6`, `libice6`, `libsm6`, and `libfontconfig1`.

### Mac

Open the matching disk image for Apple Silicon or Intel, or unzip the matching zip, then copy the `.app` to Applications. These builds are unsigned. The first time, right-click the app and choose Open. If macOS blocks the binary, run `chmod +x` on `Contents/MacOS/PostManager` inside the app.

## Updates

An officer can open **Settings → Updates** and choose **Check for updates**. The app also checks GitHub releases when it starts. If a newer release is found, the app asks before downloading and installing it. Records stay in the existing data folder.

On first launch of a new install, create the first officer account. Then open Settings and enter the post name and dues amounts.

## Web UI

The Windows, Linux, and Mac apps can serve the same screens in a browser over HTTPS. The server stays off until an officer turns it on.

Once the web UI or API is enabled, the server starts as soon as the desktop app starts. It does not wait for a desktop sign-in. Browser users still sign in with an officer, staff, or canteen manager account.

1. Open the desktop app.
2. Go to **Settings → Network**.
3. Check **Enable web UI**, and **Enable API** if another program should call `/api`.
4. Choose **This computer only (localhost)** or **Local network**.
5. Leave the port at `5080` unless that port is already in use.
6. Choose **Save network settings**.

Then open the address shown in Settings:

- Localhost: `https://127.0.0.1:5080`
- Local network: the computer’s LAN addresses listed in Settings, such as `https://192.168.1.20:5080`

The app creates a local HTTPS certificate the first time the server starts. The public certificate is stored beside the database:

- Windows: `%LocalAppData%\VfwPostManager\web-https.cer`
- Linux: `~/.local/share/VfwPostManager/web-https.cer`
- Mac: `~/Library/Application Support/VfwPostManager/web-https.cer`

This computer tries to trust that certificate for the signed-in user. Other computers on the network may show a certificate warning until they trust the `.cer` file.

Sign in with the same username and password used in the desktop app. The first officer account is still created only in the desktop app. Officers can add Staff or Canteen Manager accounts in Settings. Staff sign in from a browser and get the membership kiosk: look up a member, update that member's information, add a new member, or renew one and record the dues. Staff accounts cannot open the desktop app, reports, import, activity, settings, inventory, or delete members.

Canteen Manager accounts can sign in on the desktop app and the web UI. They can use Inventory and see inventory activity. They cannot open Members, Reports, membership Import / Export, Settings, account admin, backup restore, or network settings.

Officers can open **Activity** to see who signed in and who added, updated, deleted, imported, or restored records. The log stores the account name, the action, and a short description. It does not store passwords.

The browser pages adjust for desktop, tablet, and phone screens. On a smaller screen, use **Menu** to open the navigation. Click a member row to select it, then use **Edit**, or double-click the row to open the record.

If both the web UI and API are off, the app does not listen. If only the API is on, `/api` works and the browser pages stay unavailable. If the web UI is on, the pages and the API they need are available.

HTTP is not served. Open the `https://` address. The firewall may ask to allow the app the first time local network access is enabled.

## Inventory

Plugins stay off until an officer turns them on in **Settings → Plugins**. Inventory is the first plugin. It tracks bar and kitchen stock, including drinks, snacks, prepared food, ingredients, and supplies. Each item stores the vendor it typically comes from.

Use one CSV or Excel template for catalog setup, daily updates, and current-stock export:

- `Sku`, `Name`, `Category`, `Unit`, `Vendor`, `OnHand`, `ParLevel`, `ReorderPoint`, `UnitCost`
- `UpdateType`: `Count`, `Sale`, or `Receive`
- `UpdateQuantity`, `UpdateDate`, `Notes`

A count sets on-hand to the update quantity. A sale subtracts that quantity. A receive adds it. A blank update type creates or updates the item and leaves stock unchanged. Low stock means on-hand is at or below the reorder point. The suggested order quantity is par minus on-hand, or zero if that would be negative.

Build a draft order from low-stock items, grouped by vendor. Edit quantities if needed, export or print the vendor order list, mark the order Ordered, then mark it Received when the product arrives.

## Membership types

- **VFW Post** and **VFW Auxiliary** follow national membership. Store the national member number. The membership period runs from the signup or renewal date for one year.
- **Associate** is for veterans who do not meet Post or Auxiliary requirements. The membership year is 1 January through 31 December.
- **Social** membership requires a sponsor, unless the Social member is marked Grandfathered. When choosing a sponsor, type a name or member number in the search box to narrow the list. Officers set in Settings which membership types may sponsor new Social members, and how many new Social members one person of that type may sponsor from January 1 through December 31. A limit of 0 means that type cannot sponsor. A blank limit means no yearly cap. The count starts over on January 1. Social members use the same calendar year as Associate members. Grandfathered Social members must renew by June 30 of the calendar year. If they do not, the application removes grandfathered status after that date.
- **VFW Post** and **VFW Auxiliary** members can be marked as life members. Life members do not owe annual dues and do not lapse.

## Dues

Officers set the annual amount for each type in Settings. They also set the proration rules: whether proration is on, the cutoff date, the charge after that date, and which membership types use it. The starting rule is a half fee after 30 June for Associate and Social members.

- Associate and Social: calendar year from 1 January through 31 December. A payment after the cutoff uses the saved proration charge for the rest of that year.
- VFW Post and Auxiliary: full annual fee for a 12-month period from the signup or renewal date, unless proration is turned on for those types.
- Active members show as paid until the membership period ends, unless dues are marked unpaid. Lapsed, deceased, and transferred members are not paid.
- The dashboard shows new memberships paid and this year's new-membership revenue from the first dues payment of a member added in the app. Renewals and payments imported with the existing roster are not included.

## Run from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then from this folder:

Windows:

```powershell
dotnet run --project src/MembershipManager/MembershipManager.csproj
```

After the app starts, enable the browser UI from **Settings → Network** if you want to use it. The web server starts with the app and does not wait for desktop sign-in.

Linux or Mac:

```bash
dotnet run --project src/MembershipManager.Desktop/MembershipManager.Desktop.csproj
```

On first launch, create the first officer account. Then open Settings and enter the post name and dues amounts. The Linux and Mac apps use the same **Settings → Network** controls and HTTPS web UI as Windows.

## Publish from source

Build every platform from Windows with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/publish.ps1
```

That writes:

- `publish\PostManager.exe`, `publish\VFW-Post-Manager-Setup.exe`, and `publish\win-x64\` for Windows
- `publish\linux-x64\` and `publish\vfw-post-manager_1.5.7_amd64.deb` for Ubuntu/Debian
- `publish\VFW Post Manager-osx-arm64.app`, `publish\VFW-Post-Manager-osx-arm64.zip`, and `publish\VFW-Post-Manager-osx-arm64.dmg` for Apple Silicon Macs
- `publish\VFW Post Manager-osx-x64.app`, `publish\VFW-Post-Manager-osx-x64.zip`, and `publish\VFW-Post-Manager-osx-x64.dmg` for Intel Macs

The published apps do not need a separate .NET install.

### Windows

```powershell
dotnet publish src/MembershipManager/MembershipManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Run `publish\PostManager.exe` on the post computer.

### Ubuntu or Debian

Install the `.deb`:

```bash
sudo apt install ./vfw-post-manager_1.5.7_amd64.deb
```

Or run `publish/linux-x64/PostManager`. Keep that whole folder together; the app needs the runtime files beside the binary. The Linux desktop needs the usual X11 libraries, including `libx11-6`, `libice6`, `libsm6`, and `libfontconfig1`.

### Mac

Open the matching `.dmg` or unzip the matching zip, then copy the `.app` for Apple Silicon or Intel to Applications. These builds are unsigned. The first time, right-click the app and choose Open. If macOS blocks the app, run `chmod +x` on `Contents/MacOS/PostManager` and the `.dylib` files beside it.

## Data location and backup

The database file is:

- Windows: `%LocalAppData%\VfwPostManager\membership.db`
- Linux: `~/.local/share/VfwPostManager/membership.db`
- Mac: `~/Library/Application Support/VfwPostManager/membership.db`

If this computer still has records in the older `VfwMembershipManager` folder, the app copies `membership.db`, application scans, and the HTTPS certificate into `VfwPostManager` on first launch. The older folder is left in place.

Application scans are stored beside the database in an `applications` folder.

Use **Import / Export → Back up database** to copy the database and the application files. Restore replaces the current database and, when the backup includes them, the application scans. Export members and payments to CSV or Excel for a spreadsheet copy.

Open a member and use **Attach application** to store a PDF, JPG, PNG, TIFF, or similar scan.

## Tests

```powershell
dotnet test
```
