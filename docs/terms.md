---
description: "The plain-language terms for using CimCity and its scripts."
---

# Terms

CimCity is a free learning tool for exploring the Windows Common Information Model (CIM) and Windows Management Instrumentation (WMI). These terms are in plain language. When you use the site or its scripts, you accept them.

*Last updated November 27, 2026*

## Provided as is <a href="#provided-as-is" id="provided-as-is"></a>

CimCity is provided as is, with no warranty of any kind. It might have bugs, show something wrong, or stop working. You use it at your own risk, and nobody behind CimCity is liable for any loss or damage that comes from using it.

## A learning tool, not a management product <a href="#a-learning-tool" id="a-learning-tool"></a>

CimCity helps you understand how CIM, WMI, and the Microsoft Configuration Manager SMS Provider fit together. It isn't built or supported for managing, monitoring, or auditing production systems. Don't make decisions about real systems based only on what the city shows.

## Run the scripts only where you're allowed to <a href="#run-the-scripts" id="run-the-scripts"></a>

`Export-CimCity.ps1` and the desktop app read system information. With `-ConfigMgr`, the exporter reads your Configuration Manager site.

- Run them only on machines and sites that you own or are authorized to manage.
- Follow your organization's rules for handling what they collect.
- Read a script before you run it.

Today, every part of CimCity is read-only: it doesn't change any setting, class, or object. If a later version of the desktop app can run CIM methods or other actions that change a real system, you're responsible for checking and confirming each one before it runs.

## Your data <a href="#your-data" id="your-data"></a>

Exports and live data stay on your machine and in your browser. To learn what CimCity reads and where it goes, see [Privacy](privacy.md). You're responsible for what you do with an export, including who you share it with.

## Not affiliated with Microsoft <a href="#not-affiliated-with-microsoft" id="not-affiliated-with-microsoft"></a>

CimCity isn't affiliated with, endorsed by, or sponsored by Microsoft. Microsoft, Windows, Configuration Manager (ConfigMgr), and Windows Management Instrumentation are trademarks of the Microsoft group of companies.

## The code <a href="#the-code" id="the-code"></a>

CimCity's code is released under the [MIT License](/LICENSE.txt). You can use, copy, change, and share it, as long as the license text comes with it. It comes with no warranty.

The map's art (its buildings, roads, vehicles, people and building sites) is made from [Kenney](https://kenney.nl)'s game assets, which are public domain (CC0). Credit isn't required, but it's given gladly: thank you, Kenney.

## Changes and questions <a href="#changes-and-questions" id="changes-and-questions"></a>

These terms might change. The date at the top shows the last update. If you have questions, send an email to [hello@cimcity.app](/contact/).
