# VFW Membership Manager

Windows desktop application for a local VFW post. Records stay on this computer in a SQLite database. Several officers can each have a login; every account has the same permissions.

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

## Run from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then from this folder:

```powershell
dotnet run --project src/MembershipManager/MembershipManager.csproj
```

On first launch, create the first officer account. Then open Settings and enter the post name and dues amounts.

## Publish a Windows app

```powershell
dotnet publish src/MembershipManager/MembershipManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Run `publish\MembershipManager.exe` on the post computer. The published app does not need a separate .NET install.

## Data location and backup

The database file is:

`%LocalAppData%\VfwMembershipManager\membership.db`

Application scans are stored beside it in `%LocalAppData%\VfwMembershipManager\applications`.

Use **Import / Export → Back up database** to copy the database and the application files. Restore replaces the current database and, when the backup includes them, the application scans. Export members and payments to CSV or Excel for a spreadsheet copy.

Open a member and use **Attach application** to store a PDF, JPG, PNG, TIFF, or similar scan.

## Tests

```powershell
dotnet test
```
