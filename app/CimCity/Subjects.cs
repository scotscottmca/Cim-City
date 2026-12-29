using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Which district a class belongs in (statement 9), from its name alone: reading more would mean opening every class.
static class Subjects
{
    public const string General = "Civic Centre";

    // The first that matches wins, so what a class is about comes before what it's made of: a printer driver is printing.
    static readonly (string district, Regex names)[] Rules =
    [
        ("Performance", Names("^Win32_Perf|Counter|Statistic|Reliability|WinSAT|Metric")),
        ("Events", Names("Event(?!log)|Trace|Indication|_Post$|_Pre$|^MSFT_Net[A-Z]|^MSFT_NCProv|Consumer|Filter(?!ing)")),
        ("Printing", Names("Print|Spool")),
        ("Security", Names("Security|Account|Logon|LoggedOn|Trustee|ACE$|SID|LUID|Privilege|Token|Access|Auditing|(?<!Order|Program)Group(?!Policy)|User(?!Mode)|Credential|Cert|Tpm|BitLocker|Encrypt|Defender|MpThreat|Firewall|Guard|Owner|Auth")),
        ("Storage", Names("Disk|Volume|Partition|Shadow|File|Directory|Folder|Storage|Tape|CDROM|Media(?!Info)|Mount|Cache|Quota|Share|Dfs|Raid|Defrag|Smb|iSCSI|Backup|Dedup")),
        ("Networking", Names("Net(?!Meeting)|IP(?!roperty)|Tcp|Udp|Dns|Dhcp|Route|Protocol|(?<!Serial|Parallel|Print)Port(?!able)|Ping|Wifi|WLAN|Wwan|Ethernet|Vpn|Socket|Switch|Lan(?!g)|NDIS|Remote|RDMA|Bridge|Tunnel|Http|Url|Proxy|Connection|SAP$|ServiceAccessPoint")),
        ("Services", Names("Service|LoadOrder|Driver(?!Dll)|DependentS")),
        ("Processes", Names("Process(?!or)|Thread|Job|Session|Module|Startup|CommandLine|Task")),
        ("Software", Names("Software|Product|Patch|Install|MSI|Program|Application|COM[A-Z]|ClassicCOM|DCOM|ComClass|ODBC|Action|Check|Font|Mime|TypeLibrary|ProgID|Ini|Binary|Feature|Update|QuickFix|Package|Component|License|Licensing|App[A-Z_]|Specification|Condition|Codec|Shortcut|_Property$|Bios.*Feature")),
        ("Hardware", Names("Device|Controller|Processor|Memory|BIOS|Battery|Fan|Probe|Sensor|Bus|USB|SCSI|IDE|1394|Keyboard|Monitor|Pointing|Mouse|Slot|Board|Enclosure|Refrigerat|HeatPipe|Cool|Therm|Temperature|Voltage|Current(?!Time)|IRQ|DMA|PnP|PNP|Modem|Video|Sound|Audio|Display|Chip|Card|Rack|Physical|Power|Hardware|Serial|Parallel|Infrared|Gpu|Acpi|Uefi")),
        ("System", Names("System|Boot|Registry|Time|Environment|Desktop|Setting|Configuration|Profile|Recovery|Server|Resource|Page|Locale|Policy|Mdm|Win32_|Provider|Windows")),
    ];

    static Regex Names(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    public static string Of(string name)
    {
        foreach (var (district, names) in Rules) if (names.IsMatch(name)) return district;
        return General;
    }

    // Fewer than this isn't a district: a street or two of odds and ends, which belong in the centre.
    const int Few = 4;

    public static SortedDictionary<string, List<string>> Districts(IEnumerable<string> classes)
    {
        var all = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var g in classes.GroupBy(Of)) all[g.Key] = g.ToList();
        var few = all.Where(d => d.Value.Count < Few).Select(d => d.Key).ToList();
        var centre = few.SelectMany(d => all[d]).ToList();
        foreach (var d in few) all.Remove(d);
        if (all.TryGetValue(General, out var there)) there.AddRange(centre);
        else if (centre.Count > 0 || all.Count == 0) all[General] = centre;   // a namespace with no classes, or none we may see, has ground too
        return all;
    }
}
