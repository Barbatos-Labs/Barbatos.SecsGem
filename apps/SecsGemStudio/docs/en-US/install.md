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

Once a day Studio asks GitHub which versions there are. When there is a newer one, a green dot appears beside the
version at the top right. No window opens and no question comes. Click on the version, and you read what is new in
each of them.

![The versions of Studio: the list on the left, what is new in the newest one on the right](versions.png)

The green button there fetches the newer version and compares it with what GitHub says of that file. Then Studio
asks about what is not saved, the installer closes it, and it opens again with your project. If you have closed
the list in the meantime, it only fetches, and installs when you press the button again.

| You want | Do this |
| --- | --- |
| It should not ask by itself | Take the tick from **Ask GitHub once a day**. It asks then only when you open the list, or choose **Ask again** |
| To update a computer without a network | Bring the newer installer there, open it and choose to reinstall, or upgrade. The older Studio does not have to be removed |
| To update a Studio that was extracted from the `.zip` | The button opens the page of that version. Take the newer `.zip` from there and extract it into a new folder |

Nothing about you, your projects or this Studio is sent. GitHub sees what it sees of everybody who opens one of its
pages: the address of your network, and that it was a Studio that asked. Without a network Studio works as always
and does not speak of it.

The comparison finds a file that was damaged or changed on its way. It does not say who has made it: the installer
is not signed, so Windows can warn of the newer one as it did of the first.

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
