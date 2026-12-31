# Install, update, remove

## What the computer needs

Windows 10 version 1809 or later, or Windows 11, with 64 bits, and about 200 MB. Nothing else: .NET comes with
it, no administrator is needed, and no network.

## Install

1. Open `SecsGemStudio-<version>-setup.exe`.
2. Windows may say “Windows protected your PC”, because the file is not signed. [Check the
   file](#check-the-file) first. Then choose “More info” and “Run anyway”.
3. Choose a language. Studio will speak it as well, and you can change it there at any time.
4. Leave the folder as it is, go on, and choose “Install”.

Studio is in the start menu after that. A double click on a package (`.sgspkg`) opens it.

## Without installing

Where nothing may be installed, take `SecsGemStudio-<version>-portable.zip`. Extract all of it into a folder
and start `SecsGemStudio.exe` there. It is the same program. Only the double click on a package is missing:
open one with **Open a package**.

## Check the file

Whoever gave you the file has given you `SHA256SUMS.txt` with it. This says what your copy has:

```powershell
Get-FileHash .\SecsGemStudio-*
```

It has to be the same, whether the letters are large or small. If it is not, do not open the file.

## Update

Open the newer installer. The older Studio does not have to be removed. One that is open is closed for it, and
asks you first if something is not saved.

## Remove

In the settings of Windows, under the installed apps, choose SecsGemStudio and uninstall it. Your projects
stay where they are. What you have set stays as well, in `%LOCALAPPDATA%\Barbatos Labs\SecsGemStudio`. Delete
that folder if you do not want it any more.

## On many computers

```
SecsGemStudio-<version>-setup.exe /VERYSILENT /LANG=en
```

It installs without a question, for whoever starts it. `/LANG=vi` is Vietnamese. With `/ALLUSERS` it is for
everybody on that computer, and then an administrator has to start it.
