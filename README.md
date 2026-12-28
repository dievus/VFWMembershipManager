# VFW Membership Manager

Desktop application for a local VFW post. Records stay on this computer in a SQLite database. Several officers can each have a login; every account has the same permissions.

Windows uses the original WPF app. Linux and Mac use a separate desktop build with the same screens and records.

## Download

Get the latest files from the [GitHub releases](https://github.com/dievus/VFWMembershipManager/releases) page:

- **Windows:** `MembershipManager.exe`
- **Ubuntu or Debian:** `vfw-membership-manager_1.2.0_amd64.deb`
- **Apple Silicon Mac:** `VFW-Membership-Manager-osx-arm64.zip`
- **Intel Mac:** `VFW-Membership-Manager-osx-x64.zip`

These builds are self-contained. The computer does not need a separate .NET install. Existing records stay on that computer.

### Windows

Download `MembershipManager.exe` and run it. If Windows SmartScreen asks, choose More info, then Run anyway.

### Ubuntu or Debian

```bash
sudo apt install ./vfw-membership-manager_1.2.0_amd64.deb
```

The app then appears as VFW Membership Manager. The Linux desktop needs the usual X11 libraries, including `libx11-6`, `libice6`, `libsm6`, and `libfontconfig1`.

### Mac

Unzip the matching file for Apple Silicon or Intel, then copy the `.app` to Applications. These builds are unsigned. The first time, right-click the app and choose Open. If macOS blocks the binary, run `chmod +x` on `Contents/MacOS/MembershipManager` inside the app.

On first launch of a new install, create the first officer account. Then open Settings and enter the post name and dues amounts.

## Membership types

- **VFW Post** and **VFW Auxiliary** follow national membership. Store the national member number. The membership period runs from the signup or renewal date for one year.
- **Associate** is for veterans who do not meet Post or Auxiliary requirements. The membership year is 1 January through 31 December.
- **Social** membership requires a sponsor who is an active VFW Post, Auxiliary, or Associate member, unless the Social member is marked Grandfathered. Social members use the same calendar year as Associate members. Grandfathered Social members must renew by June 30 of the calendar year. If they do not, the application removes grandfathered status after that date.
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

Linux or Mac:

```bash
dotnet run --project src/MembershipManager.Desktop/MembershipManager.Desktop.csproj
```

On first launch, create the first officer account. Then open Settings and enter the post name and dues amounts.

## Publish from source

Build every platform from Windows with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/publish.ps1
```

That writes:

- `publish\MembershipManager.exe` and `publish\win-x64\` for Windows
- `publish\linux-x64\` and `publish\vfw-membership-manager_1.2.0_amd64.deb` for Ubuntu/Debian
- `publish\VFW Membership Manager-osx-arm64.app` for Apple Silicon Macs
- `publish\VFW Membership Manager-osx-x64.app` for Intel Macs

The published apps do not need a separate .NET install.

### Windows

```powershell
dotnet publish src/MembershipManager/MembershipManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Run `publish\MembershipManager.exe` on the post computer.

### Ubuntu or Debian

Install the `.deb`:

```bash
sudo apt install ./vfw-membership-manager_1.2.0_amd64.deb
```

Or run `publish/linux-x64/MembershipManager`. Keep that whole folder together; the app needs the runtime files beside the binary. The Linux desktop needs the usual X11 libraries, including `libx11-6`, `libice6`, `libsm6`, and `libfontconfig1`.

### Mac

Copy the matching `.app` for Apple Silicon or Intel. These builds are unsigned. The first time, right-click the app and choose Open. If macOS blocks the app, run `chmod +x` on `Contents/MacOS/MembershipManager` and the `.dylib` files beside it.

## Data location and backup

The database file is:

- Windows: `%LocalAppData%\VfwMembershipManager\membership.db`
- Linux: `~/.local/share/VfwMembershipManager/membership.db`
- Mac: `~/Library/Application Support/VfwMembershipManager/membership.db`

Application scans are stored beside the database in an `applications` folder.

Use **Import / Export → Back up database** to copy the database and the application files. Restore replaces the current database and, when the backup includes them, the application scans. Export members and payments to CSV or Excel for a spreadsheet copy.

Open a member and use **Attach application** to store a PDF, JPG, PNG, TIFF, or similar scan.

## Tests

```powershell
dotnet test
```
