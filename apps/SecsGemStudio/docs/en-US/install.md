# Install, update, remove

## What the computer needs

Windows 10 version 1809 or later, or Windows 11, with 64 bits, and about 200 MB. Nothing else: .NET comes with
it, no administrator is needed, and no network.

## Install

1. Open `secsgemstudio-v<version>-setup.exe`.
2. Windows may say “Windows protected your PC”, because the file is not signed. [Check the
   file](#check-the-file) first. Then choose “More info” and “Run anyway”.
3. Choose a language. Studio will speak it as well, and you can change it there at any time.
4. Leave everything as it is, choose “Next” twice, and then “Install”.

Studio is in the start menu after that, under “Barbatos Labs”. A double click on a package (`.sgspkg`) opens
it.

## Without installing

Where nothing may be installed, take `secsgemstudio-v<version>-portable.zip`. Extract all of it into a folder
and start `SecsGemStudio.exe` there. It is the same program. Only the double click on a package is missing:
open one with **Open a package**.

## Check the file

Whoever gave you the file has given you `SHA256SUMS.txt` with it. This says what your copy has:

```powershell
Get-FileHash .\secsgemstudio-*
```

It has to be the same, whether the letters are large or small. If it is not, do not open the file.

## Update

Open the newer installer and choose to reinstall, or upgrade. The older Studio does not have to be removed.
One that is open is closed for it, and asks you first if something is not saved.

## Remove

In the settings of Windows, under the installed apps, choose SecsGemStudio and uninstall it. Your projects
stay where they are. What you have set stays as well, in the folder below. Delete it if you do not want it any
more.

```
%LOCALAPPDATA%\Barbatos Labs\{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}
```

## On many computers

```
secsgemstudio-v<version>-setup.exe /VERYSILENT /LANG=english
```

It installs without a question, for whoever starts it. `/LANG=vietnamese` is Vietnamese. With `/ALLUSERS` it
is for everybody on that computer, and then an administrator has to start it.
