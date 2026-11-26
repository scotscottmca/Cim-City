---
description: "What CimCity reads, what stays on your machine, and which services see your visit."
---

# Privacy

CimCity is a static website. It has no accounts, no database, and no server code, so there's nowhere for it to keep your data.

*Last updated November 16, 2026*

## Files you import stay in your browser <a href="#files-you-import" id="files-you-import"></a>

When you drop an export into **Data**, your browser reads the file on your own device. The file is never uploaded, and nothing is stored on a server. When you close the tab, it's gone.

The city remembers a few small display settings in your browser's local storage: light or dark theme, whether the welcome panel is open, and which intro panels you closed. They never leave your device.

## What the export script collects <a href="#what-the-export-script-collects" id="what-the-export-script-collects"></a>

`Export-CimCity.ps1` runs on your Windows machine and writes one JSON file there. It sends nothing anywhere. The file contains:

- **Schema**: every class in the namespaces the script reads, with property names and types, key properties, and method names. It also has the computer name, the Windows edition, and the export time.
- **Sample instances**: an instance count and up to three sample objects per class. To change how many, use `-MaxInstances`. These are real values from your machine, and they can include user names, serial numbers, file paths, and process command lines.
- **Performance snapshot**: CPU, memory, disk, and network load, and the names of the five busiest processes.

The script never reads some classes, because reading them is slow or has side effects. Examples are `Win32_Product` and the other Windows Installer classes, file and directory classes, and event logs. It limits account classes to local accounts, so it doesn't list your whole domain.

With `-ConfigMgr`, the script reads the Microsoft Configuration Manager SMS Provider instead. The SMS Provider holds details about your devices, users, collections, and deployments, plus deployment and software update status.

{% hint style="warning" %}
Read an export before you share it. For a file with no machine details in the instances, run the script with `-NoInstances`.
{% endhint %}

```powershell
.\Export-CimCity.ps1 -NoInstances
```

This keeps the schema and the performance snapshot, and leaves out every instance.

## Live mode stays on your machine <a href="#live-mode" id="live-mode"></a>

The desktop app answers the page in-process, over a message channel inside its own window. It opens no network port. It reads the computer it runs on, and makes a network connection only when you open another machine at the City Gate and say Yes in its dialog: then it reads that machine over WinRM or DCOM, signed in as you or as the account you type into the Windows credential prompt. What it reads stays in the app; nothing goes to CimCity or anyone else.

The page hides process command lines until you choose to show them, because they can contain secrets.

## Services that see your visit <a href="#services-that-see-your-visit" id="services-that-see-your-visit"></a>

- **GitHub Pages** hosts this site. Like any web server, GitHub receives your IP address and browser details when you load a page or download a script, and might keep them in its server logs. For more information, see the [GitHub General Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
- **Cloudflare** provides DNS for cimcity.app, so it answers the lookup your device makes to find the site. For more information, see the [Cloudflare Privacy Policy](https://www.cloudflare.com/privacypolicy/).
- **Fonts** come from this site. No request goes to Google Fonts or any other font service.

## No cookies, analytics, or tracking <a href="#no-cookies" id="no-cookies"></a>

CimCity sets no cookies and uses no analytics, ads, or tracking scripts. If that ever changes, this page will say so first.

## Questions <a href="#questions" id="questions"></a>

Send an email to [hello@cimcity.app](/contact/). Security reports go to the same address. Don't attach an export or anything from your machine.
