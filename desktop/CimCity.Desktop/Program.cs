// CimCity desktop: the learn-mode page in a WebView2 window, with live mode answered in-process.
// The page's api() posts {id, path} over chrome.webview; LiveHost answers the same GET calls,
// JSON shapes and problem codes as docs/live-contract.md, read-only.
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Web;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        int st = Array.IndexOf(args, "--selftest");
        if (st >= 0)
        {
            // Optional output file (selftest.cmd passes one): a windowed exe often has no stdout to write to.
            if (st + 1 < args.Length) Console.SetOut(new StreamWriter(args[st + 1]) { AutoFlush = true });
            // A check that throws is a FAIL line and exit 1, never an unhandled crash (0xE0434352) with no summary.
            try { return SelfTest().GetAwaiter().GetResult(); }
            catch (Exception ex) { Console.WriteLine($"FAIL selftest crashed: {ex}"); return 1; }
        }
        DropWebView2Env(Elevated());
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    // WebView2 reads WEBVIEW2_* variables: the browser to load, its arguments (a debugging port), the profile folder. Any
    // program running as this user can set them, and they reach a run as administrator too, so an elevated run drops them
    // before WebView2 starts. Unelevated runs keep them (tests/desktop.mjs opens its debugging port that way).
    internal static int DropWebView2Env(bool elevated)
    {
        if (!elevated) return 0;
        var names = Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(k => k.StartsWith("WEBVIEW2_", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var n in names) Environment.SetEnvironmentVariable(n, null);
        return names.Count;
    }

    static bool Elevated() { using var id = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }

    // Runs the bridge's handler headless against this machine and prints one line per check. Exit 0 = all passed.
    // WinExe has no console: redirect stdout to see it (Start-Process -RedirectStandardOutput, or pipe to Out-Host).
    static async Task<int> SelfTest()
    {
        var live = new LiveHost();
        (string path, int status, Func<JsonNode, bool> shape)[] checks =
        [
            ("/api/namespaces", 200, b => (int?)b["contract"] == 1 && b["namespaces"]!.AsArray().Any(n => (string?)n!["name"] == @"root\cimv2")
                                          && new[] { "count-route", "traffic", "instance", "paging", "filter" }.All(want => b["capabilities"]!.AsArray().Any(c => (string?)c == want))),
            // Never read by key (it crashes the SMS Provider), in any letter case, without a read.
            ("/api/instance?ns=root%5Ccimv2&class=SMS_SupportedPlatformsOfflineServicing&key.Name=x", 422, b => (string?)b["code"] == "skipped" && ((string?)b["detail"] ?? "").Contains("one resident at a time")),
            ("/api/instance?ns=root%5Ccimv2&class=sms_osdeploymentkitsupportedplatforms&key.Name=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instance?ns=root%5Ccimv2&class=SMS_SUPPORTEDPLATFORMSOFFLINESERVICING&key.Name=x", 422, b => (string?)b["code"] == "skipped"),
            // Never filtered either; neither class is in root\cimv2, so a read would answer 404. A plain list still reads.
            ("/api/instances?ns=root%5Ccimv2&class=SMS_SupportedPlatformsOfflineServicing&prop=Name&value=x", 422, b => (string?)b["code"] == "skipped" && ((string?)b["detail"] ?? "").Contains("filtered")),
            ("/api/instances?ns=root%5Ccimv2&class=sms_osdeploymentkitsupportedplatforms&prop=Name&value=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instances?ns=root%5Ccimv2&class=SMS_SupportedPlatformsOfflineServicing", 404, b => (string?)b["code"] == "notfound"),
            ("/api/traffic", 200, b => b["perf"]?["Win32_Process"]?["top"] is JsonArray && b["perf"]?["Win32_Processor"]?["load"] is JsonValue
                                       && b["perf"]?["Win32_LogicalDisk"]?["top"] is JsonArray && b["perf"]?["Win32_PhysicalMemory"]?["load"] is JsonValue
                                       && (double?)b["perf"]?["Win32_PhysicalMemory"]?["used"] is > 0 and var used && used <= (double?)b["perf"]?["Win32_PhysicalMemory"]?["total"]),
            ("/api/classes?ns=root%5Ccimv2", 200, b => b["classes"]!.AsArray().Any(c => (string?)c!["n"] == "Win32_OperatingSystem" && c["p"]!.AsArray().Count > 0)
                                                      && b["classes"]!.AsArray().Any(c => (string?)c!["n"] == "Win32_Process" && (int)c["c"]! > 0)),
            ("/api/classes?ns=ROOT%5CCIMV2", 200, b => (string?)b["name"] == @"root\cimv2"),   // case-insensitive, canonical name, cached
            // Event classes are recognised by the page from the system superclass the host still names (s).
            ("/api/classes?ns=root%5Ccimv2", 200, b => b["classes"]!.AsArray().Any(c => (string?)c!["n"] == "Win32_SystemTrace" && (string?)c["s"] == "__ExtrinsicEvent")),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_OperatingSystem", 200, b => (int?)b["c"] == 1 && b["i"]!.AsArray().Count == 1),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process", 200, b => (int)b["c"]! > 0),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_UserAccount", 200, b => b["i"] is JsonArray),
            ("/api/count?ns=root%5Ccimv2&class=Win32_OperatingSystem", 200, b => (int?)b["c"] == 1 && (bool?)b["cx"] == false && b["i"] == null),
            ("/api/count?ns=root%5Ccimv2&class=Win32_Process", 200, b => (int)b["c"]! > 0),
            ("/api/count?ns=root%5Ccimv2&class=Win32_UserAccount", 200, b => (int)b["c"]! >= 0),   // filtered: WHERE LocalAccount=TRUE
            ("/api/count?ns=root%5Ccimv2&class=Win32_Product", 422, b => (string?)b["code"] == "skipped"),
            ("/api/count?ns=root%5Ccimv2&class=CIM_LogicalElement", 422, b => (string?)b["code"] == "skipped"),
            ("/api/count?ns=root%5Ccimv2&class=Win32_NoSuchClassCimCity", 404, b => (string?)b["code"] == "notfound"),
            ("/api/count?ns=root%5Ccimv2&class=Win32_NoSuchClassCimCity", 404, b => (string?)b["code"] == "notfound"),   // again: from the failure cache
            ("/api/count?ns=root%5Ccimv2", 400, b => (string?)b["code"] == "missing_param"),
            // the ping provider can't list its class (it needs an Address): unsupported, by code, and remembered like a failed count.
            ("/api/count?ns=root%5Ccimv2&class=Win32_PingStatus", 502, b => (string?)b["code"] == "unsupported"),
            ("/api/count?ns=root%5Ccimv2&class=Win32_PingStatus", 502, b => (string?)b["code"] == "unsupported"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Product", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instances?ns=root%5Ccimv2&class=CIM_LogicalElement", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_NoSuchClassCimCity", 404, b => (string?)b["code"] == "notfound"),
            ("/api/instances?ns=root%5Ccimv2&class=bad%3Bclass", 400, b => (string?)b["code"] == "bad_class"),
            ("/api/instances?ns=root%5Ccimv2", 400, b => (string?)b["code"] == "missing_param"),
            ("/api/classes?ns=root%5Cnope", 400, b => (string?)b["code"] == "ns_not_allowed"),
            ("/api/nope", 404, b => (string?)b["code"] == "not_found"),
            ("/api/events?ns=root%5Ccimv2", 400, b => (string?)b["code"] == "missing_param"),
            ("/api/events?ns=root%5Ccimv2&class=bad%3Bclass", 400, b => (string?)b["code"] == "bad_class"),
            ("/api/events?ns=root%5Ccimv2&class=Win32_Product", 422, b => (string?)b["code"] == "skipped"),
            ("/api/events?ns=root%5Ccimv2&class=Win32_Process", 200, b => b["cursor"] is JsonValue && b["events"] is JsonArray && (bool?)b["lost"] == false),
            // one resident by key, paging, and a filter the host builds from one property and one value.
            ($"/api/instance?ns=root%5Ccimv2&class=Win32_Process&key.Handle={Environment.ProcessId}", 200, b => (int?)b["i"]?["ProcessId"] == Environment.ProcessId && b["i"]!.AsObject().Count > 10),
            ("/api/instance?ns=root%5Ccimv2&class=Win32_Process&key.Handle=4294967295", 404, b => (string?)b["code"] == "notfound"),
            ("/api/instance?ns=root%5Ccimv2&class=Win32_Process", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instance?ns=root%5Ccimv2&class=Win32_Product&key.IdentifyingNumber=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instance?ns=root%5Ccimv2&class=CIM_LogicalElement&key.Name=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Service&skip=1", 200, b => (int)b["c"]! > 1 && b["i"]!.AsArray().Count == Math.Min((int)b["c"]! - 1, 200)),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Service&skip=5000", 200, b => b["i"]!.AsArray().Count == 0),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Service&skip=-1", 400, b => (string?)b["code"] == "bad_param"),
            ($"/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=ProcessId&value={Environment.ProcessId}", 200, b => (int?)b["c"] == 1 && (int?)b["i"]![0]!["ProcessId"] == Environment.ProcessId),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=it%27s%5Cnot+WQL%27+OR+1%3D1", 200, b => (int?)b["c"] == 0),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=ProcessId&value=abc", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=NoSuchProperty&value=1", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_OperatingSystem&prop=Primary&value=true", 400, b => (string?)b["code"] == "bad_param"),   // no Boolean filters
            // Win32_Service is concrete and has a subclass (Win32_TerminalService), so this is the subclass rule, not the abstract one.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Service&prop=Name&value=x", 422, b => (string?)b["code"] == "skipped" && ((string?)b["detail"] ?? "").Contains("subclasses")),
            // prop and value go together; a control character is never a value or a key.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&value=x", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=a%0Ab", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=a%00b", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instance?ns=root%5Ccimv2&class=Win32_Process&key.Handle=4%00", 400, b => (string?)b["code"] == "bad_param"),
            // a parameter sent twice, and a prop that isn't a plain name (NUL), are refused.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=a&value=b", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/count?ns=root%5Ccimv2&class=Win32_Process&class=Win32_Process", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name%00&value=x", 400, b => (string?)b["code"] == "bad_param"),
            // Integers are strict, no plus sign, at most 20 digits.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=ProcessId&value=%2B4", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_LogicalDisk&prop=Size&value=000000000000000000001", 400, b => (string?)b["code"] == "bad_param"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=ProcessId&value=4", 200, b => (int?)b["c"] == 1),
            // The query is UTF-8: 600 two-byte characters are 600 characters, and U+0085 is a control character.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=" + string.Concat(Enumerable.Repeat("%C3%A9", 600)), 200, b => (int?)b["c"] == 0),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_Process&prop=Name&value=a%C2%85b", 400, b => (string?)b["code"] == "bad_param"),
            // 64-bit integers (Size is UInt64) are text in a row, and that text works as a filter value, above 2^53 too.
            ("/api/instances?ns=root%5Ccimv2&class=Win32_LogicalDisk", 200, b => b["i"]!.AsArray().Any(d => d!["Size"] is JsonValue v && v.GetValueKind() == JsonValueKind.String && ulong.TryParse((string?)v, out _))),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_LogicalDisk&prop=Size&value=72057594038579605", 200, b => (int?)b["c"] == 0),
            // Every class of the Windows Installer provider (MSIProv) is skipped like Win32_Product, on every route.
            ("/api/count?ns=root%5Ccimv2&class=Win32_SoftwareFeature", 422, b => (string?)b["code"] == "skipped" && ((string?)b["detail"] ?? "").Contains("side effects")),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_SoftwareFeature", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instances?ns=root%5Ccimv2&class=Win32_SoftwareElement&prop=Name&value=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/instance?ns=root%5Ccimv2&class=Win32_Patch&key.File=x", 422, b => (string?)b["code"] == "skipped"),
            ("/api/events?ns=root%5Ccimv2&class=Win32_SoftwareFeature", 422, b => (string?)b["code"] == "skipped"),
        ];
        var fail = 0;
        {
            var codes = LiveHost.TimeoutCode(0x00040004) && LiveHost.TimeoutCode(0x80338029) && !LiveHost.TimeoutCode(0) && !LiveHost.TimeoutCode(0x80041001);
            Console.WriteLine($"{(codes ? "ok  " : "FAIL")} the provider's timeout code (0x00040004) is a timeout, a generic failure is not");
            if (!codes) fail++;
            var noWeb = Directory.CreateTempSubdirectory("cimcity-selftest-").FullName;
            var webOk = MainForm.WebFolderOk(AppContext.BaseDirectory) && !MainForm.WebFolderOk(noWeb);
            Directory.Delete(noWeb);
            Console.WriteLine($"{(webOk ? "ok  " : "FAIL")} the web folder is found next to the exe, and missed in an empty folder");
            if (!webOk) fail++;
            Environment.SetEnvironmentVariable("WEBVIEW2_SELFTEST", "1");
            var kept = DropWebView2Env(false) == 0 && Environment.GetEnvironmentVariable("WEBVIEW2_SELFTEST") == "1";
            var dropped = DropWebView2Env(true) >= 1 && !Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k => k.StartsWith("WEBVIEW2_", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"{(kept && dropped ? "ok  " : "FAIL")} WEBVIEW2_* variables are kept unelevated and dropped elevated (this run: elevated={Elevated()})");
            if (!(kept && dropped)) fail++;
            // the gate for web messages and navigation. Only https://cimcity.example/ and what is under it is ours.
            string[] ours = ["https://cimcity.example/", "https://cimcity.example/learn/index.html", "https://cimcity.example/learn/index.html?traffic=5#configmgr"];
            string[] notOurs =
            [
                "https://cimcity.example.evil.test/", "https://cimcity.example.evil/", "https://example.com/", "https://evil.test/https://cimcity.example/",
                "http://cimcity.example/", "https://cimcity.example", "https://cimcity.example:444/", "https://cimcity.example@evil.test/",
                "https://user@cimcity.example/", "https://CIMCITY.EXAMPLE/learn/index.html", "HTTPS://cimcity.example/", "https://cimcity.example./",
                "file:///C:/web/learn/index.html", "about:blank", "javascript:alert(1)", "data:text/html,x", "blob:https://cimcity.example/0",
                " https://cimcity.example/", "",
            ];
            var wrong = ours.Where(u => !MainForm.Ours(u)).Concat(notOurs.Where(u => MainForm.Ours(u))).ToList();
            Console.WriteLine($"{(wrong.Count == 0 ? "ok  " : "FAIL")} the origin gate: {ours.Length} URIs of the page are ours, {notOurs.Length} others are not {string.Join(" ", wrong)}");
            if (wrong.Count > 0) fail++;
            // access denied in the MI result or in the HRESULT (a provider can wrap it in a generic failure) is denied.
            var map = LiveHost.Code(2, 0) == "denied" && LiveHost.Code(1, 0x80041003) == "denied" && LiveHost.Code(1, 0x80070005) == "denied"
                      && LiveHost.Code(6, 0) == "notfound" && LiveHost.Code(1, 0x00040004) == "timeout" && LiveHost.Code(1, 0x80041001) == "failed"
                      && LiveHost.Code(7, 0) == "unsupported" && LiveHost.Code(1, 0x8004100C) == "unsupported";
            Console.WriteLine($"{(map ? "ok  " : "FAIL")} CIM errors map from the MI result and the HRESULT: access denied in either is denied, not supported is unsupported");
            if (!map) fail++;
            // the no-role check reads the group from this account's token (Users: yes, Guests: no; names from SIDs, so any language).
            string Group(string sid) => new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value;
            var role = LiveHost.SiteRole(Group("S-1-5-32-545")) && !LiveHost.SiteRole(Group("S-1-5-32-546")) && LiveHost.SiteRole("CimCity No Such Group");
            Console.WriteLine($"{(role ? "ok  " : "FAIL")} the no-role check reads the token: in Users, not in Guests, true when the group doesn't exist");
            if (!role) fail++;
            using (var inst = new CimInstance("CimCity_Test"))
            {
                var text = new string('k', 300);
                inst.CimInstanceProperties.Add(CimProperty.Create("ObjectId", text, CimType.String, CimFlags.Key));
                inst.CimInstanceProperties.Add(CimProperty.Create("Note", text, CimType.String, CimFlags.None));
                var row = LiveHost.Row(inst);
                var whole = (string?)row["ObjectId"] == text && ((string?)row["Note"])!.Length == 203;
                Console.WriteLine($"{(whole ? "ok  " : "FAIL")} a key is never cut in a list row; other long strings are");
                if (!whole) fail++;
            }
            var big = LiveHost.Plain(72057594038579605UL) is "72057594038579605" && LiveHost.Plain(-72057594038579605L) is "-72057594038579605" && LiveHost.Plain(7U) is 7U;
            Console.WriteLine($"{(big ? "ok  " : "FAIL")} 64-bit integers leave as text, 32-bit as numbers");
            if (!big) fail++;
        }
        // when the WMI host that serves the performance classes passes its memory quota, root\cimv2 keeps only a few
        // Win32_Perf* classes (3 of 743 on a lab VM) and eight checks below fail for no fault of ours. Say that, and stop.
        {
            var (_, cls) = await live.Handle("/api/classes?ns=root%5Ccimv2", CancellationToken.None);
            var perf = cls["classes"]?.AsArray().Count(c => ((string?)c!["n"] ?? "").StartsWith("Win32_Perf", StringComparison.OrdinalIgnoreCase)) ?? 0;
            if (perf < 100)
            {
                Console.WriteLine($"FAIL the machine's WMI performance classes are missing ({perf} Win32_Perf* classes in root\\cimv2, usually about 750). " +
                                  "Stop the WmiPrvSE process that hosts WmiPerfClass, then run the self-test again.");
                Console.WriteLine("selftest: stopped, this machine's WMI is not ready");
                return 1;
            }
        }
        foreach (var (path, want, shape) in checks)
        {
            var sw = Stopwatch.StartNew();
            var (status, body) = await live.Handle(path, CancellationToken.None);
            var ok = status == want && shape(body);
            var text = body.ToJsonString();
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {status} {path} {sw.ElapsedMilliseconds}ms {text[..Math.Min(200, text.Length)]}");
            if (!ok) fail++;
        }
        // a read by key or a filtered read that answers 0x00040004 (what the SMS Provider crash looked like) stops such reads of
        // that class for the session; another failure doesn't, and its list still reads.
        {
            const string q = "ns=root%5Ccimv2&class=Win32_ComputerSystem";
            live.KeyCrash(0x80041001, @"root\cimv2", "Win32_ComputerSystem");
            var (s0, _) = await live.Handle($"/api/instance?{q}&key.Name=CimCityNoSuchName", CancellationToken.None);
            live.KeyCrash(0x00040004, @"root\cimv2", "Win32_ComputerSystem");
            var (s1, b1) = await live.Handle($"/api/instance?{q}&key.Name=CimCityNoSuchName", CancellationToken.None);
            var (s2, b2) = await live.Handle("/api/instances?ns=root%5Ccimv2&class=win32_computersystem&prop=Name&value=x", CancellationToken.None);
            var (s3, _) = await live.Handle($"/api/instances?{q}", CancellationToken.None);
            var ok = s0 != 422 && s1 == 422 && ((string?)b1["detail"] ?? "").Contains("0x00040004") && s2 == 422 && (string?)b2["code"] == "skipped" && s3 == 200;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} a by-key read that answers 0x00040004 blocks reads by key and filter for the session: {s0} {s1} {s2} {s3}");
            if (!ok) fail++;
        }
        // The Services desk: locked until the app's own dialog says yes, bad names and undeclared parameters refused, and one
        // harmless real call: Win32_Process.GetOwner on this process reads its owner and changes nothing. Logged to a temp file.
        {
            var log = Path.Combine(Path.GetTempPath(), $"cimcity-selftest-invoke-{Environment.ProcessId}.log");
            live.InvokeLog = log;
            var pid = Environment.ProcessId;
            var me = $"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=GetOwner&key.Handle={pid}";
            static string Code(JsonNode b) => (string?)b["code"] ?? "";
            // The call's Yes/No, answered in-process here (MainForm shows the real dialog): every text asked is kept.
            var asked = new List<string>();
            live.ConfirmCall = t => { asked.Add(t); return false; };
            using var ping = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
            var kill = $"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=Terminate&key.Handle={ping.Id}";
            (string what, Func<Task<bool>> run)[] desk =
            [
                ("refused while locked", async () => (await live.Handle(me, CancellationToken.None)) is (403, var b) && Code(b) == "locked"),
                ("unlock refused when the app's dialog says no", async () => { live.ConfirmUnlock = () => false; return (await live.Handle("/api/unlock?on=1", CancellationToken.None)) is (403, var b) && Code(b) == "locked" && !live.Unlocked; }),
                ("unlock when it says yes", async () => { live.ConfirmUnlock = () => true; return (await live.Handle("/api/unlock?on=1", CancellationToken.None)) is (200, var b) && (bool?)b["unlocked"] == true; }),
                ("/api/namespaces says invoke and unlocked", async () => (await live.Handle("/api/namespaces", CancellationToken.None)).Item2 is var b && (bool?)b["unlocked"] == true && b["capabilities"]!.AsArray().Any(c => (string?)c == "invoke")),
                ("/api/methods has GetOwner's out parameters and Create as static", async () => (await live.Handle("/api/methods?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None)) is (200, var b)
                    && b["m"]!.AsArray().Any(m => (string?)m!["n"] == "GetOwner" && m["in"]!.AsArray().Count == 0 && m["out"]!.AsArray().Any(p => (string?)p!["n"] == "User"))
                    && b["m"]!.AsArray().Any(m => (string?)m!["n"] == "Create" && (bool?)m["static"] == true && m["in"]!.AsArray().Any(p => (string?)p!["n"] == "CommandLine"))),
                ("a bad class name", async () => (await live.Handle("/api/invoke?ns=root%5Ccimv2&class=bad%3Bx&method=GetOwner", CancellationToken.None)) is (400, var b) && Code(b) == "bad_class"),
                ("a bad method name", async () => (await live.Handle($"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=bad%3Bx&key.Handle={pid}", CancellationToken.None)) is (400, var b) && Code(b) == "bad_class"),
                ("no method", async () => (await live.Handle($"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&key.Handle={pid}", CancellationToken.None)) is (400, var b) && Code(b) == "missing_param"),
                ("a method the class doesn't have", async () => (await live.Handle($"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=NoSuchMethod&key.Handle={pid}", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("an undeclared parameter", async () => (await live.Handle(me + "&in.Foo=1", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("an Out parameter sent as In", async () => (await live.Handle(me + "&in.User=x", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("a parameter of the wrong type", async () => (await live.Handle($"/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=SetPriority&key.Handle={pid}&in.Priority=abc", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("a property that isn't a key", async () => (await live.Handle(me + "&key.Name=x", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("no key", async () => (await live.Handle("/api/invoke?ns=root%5Ccimv2&class=Win32_Process&method=GetOwner", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("anything else in the query", async () => (await live.Handle(me + "&where=1", CancellationToken.None)) is (400, var b) && Code(b) == "bad_param"),
                ("a namespace not in the list", async () => (await live.Handle($"/api/invoke?ns=root%5Cnope&class=Win32_Process&method=GetOwner&key.Handle={pid}", CancellationToken.None)) is (400, var b) && Code(b) == "ns_not_allowed"),
                ("a skip-list class", async () => (await live.Handle("/api/invoke?ns=root%5Ccimv2&class=Win32_Product&method=Install&in.PackageLocation=x", CancellationToken.None)) is (422, var b) && Code(b) == "skipped"),
                ("nothing logged and nobody asked for a refusal", () => Task.FromResult((!File.Exists(log) || File.ReadAllText(log) == "") && asked.Count == 0)),
                // Declined calls are never made: Terminate on a ping started here, and the ping still runs.
                ("no one to ask declines", async () => { live.ConfirmCall = null; return (await live.Handle(kill, CancellationToken.None)) is (403, var b) && Code(b) == "declined" && !ping.HasExited; }),
                ("a No declines: 403 declined, not called, the dialog named it", async () => { live.ConfirmCall = t => { asked.Add(t); return false; };
                    return (await live.Handle(kill, CancellationToken.None)) is (403, var b) && Code(b) == "declined" && !ping.HasExited && asked is [var t]
                        && t.Contains(@"Namespace: root\cimv2") && t.Contains("Class: Win32_Process") && t.Contains("Method: Terminate") && t.Contains($"Instance: Handle = {ping.Id}")
                        && t.Contains($"Get-CimInstance -Namespace root/cimv2 -ClassName Win32_Process -Filter \"Handle = '{ping.Id}'\" | Invoke-CimMethod -MethodName Terminate"); }),
                ("each declined call is one declined line in the log", () => Task.FromResult(File.ReadAllLines(log) is [var a, var l] && JsonNode.Parse(l) is var j
                    && (bool?)j!["declined"] == true && (string?)j["method"] == "Terminate" && j["ReturnValue"] == null && (bool?)JsonNode.Parse(a)!["declined"] == true)),
                ("a Yes calls: Win32_Process.GetOwner on this process answers", async () => { live.ConfirmCall = t => { asked.Add(t); return true; };
                    return (await live.Handle(me, CancellationToken.None)) is (200, var b) && (uint?)b["ReturnValue"] == 0 && ((string?)b["out"]?["User"] ?? "") != "" && asked.Count == 2; }),
                ("the call is one more line in the log", () => Task.FromResult(File.ReadAllLines(log) is [_, _, var l] && JsonNode.Parse(l) is var j && (string?)j!["method"] == "GetOwner"
                    && (string?)j["key"]?["Handle"] == $"{pid}" && (uint?)j["ReturnValue"] == 0 && j["time"] != null && j["declined"] == null)),
                ("a password parameter is never logged", () => Task.FromResult(LiveHost.Secret("StartPassword") && LiveHost.Secret("Credential") && !LiveHost.Secret("Name"))),
                // ConfigMgr: the check alone, by name, never a call (a CI runner has no site; a machine that has one is real).
                ("ConfigMgr: only the listed methods, a client notification of a safe type to one device", () => Task.FromResult(
                    LiveHost.CmRefusal(@"root\cimv2", "Win32_Service", "StopService", new()) == null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_Collection", "RequestRefresh", new()) == null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_Collection", "DeleteAllMembers", new()) != null
                    && LiveHost.CmRefusal(@"root\ccm\ClientSDK", "CCM_ClientUtilities", "DetermineIfRebootPending", new()) == null
                    && LiveHost.CmRefusal(@"root\ccm\ClientSDK", "CCM_ClientUtilities", "RestartComputer", new()) != null
                    && LiveHost.CmRefusal(@"root\ccm\ClientSDK", "CCM_ClientUtilities", "GetMachinePolicy", new()) == null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_ClientOperation", "InitiateClientOperation", HttpUtility.ParseQueryString("in.Type=8&in.TargetResourceIDs=16777220&in.TargetCollectionID=SMS00001")) == null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_ClientOperation", "InitiateClientOperation", HttpUtility.ParseQueryString("in.Type=17&in.TargetResourceIDs=16777220&in.TargetCollectionID=SMS00001")) != null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_ClientOperation", "InitiateClientOperation", HttpUtility.ParseQueryString("in.Type=8&in.TargetCollectionID=SMS00001")) != null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_ClientOperation", "InitiateClientOperation", HttpUtility.ParseQueryString("in.Type=8&in.TargetResourceIDs=1,2&in.TargetCollectionID=SMS00001")) != null
                    && LiveHost.CmRefusal(@"root\SMS\site_LAB", "SMS_ClientOperation", "InitiateClientOperationEx", new()) != null
                    && LiveHost.CmNote("SMS_ClientOperation", "InitiateClientOperation", "Type", "8") == " (machine policy retrieval)" && LiveHost.CmNote("Win32_Service", "StopService", "Type", "8") == "")),
                ("lock", async () => (await live.Handle("/api/unlock?on=0", CancellationToken.None)) is (200, var b) && (bool?)b["unlocked"] == false),
                ("refused again once locked", async () => (await live.Handle(me, CancellationToken.None)) is (403, var b) && Code(b) == "locked"),
            ];
            foreach (var (what, run) in desk)
            {
                bool ok;
                try { ok = await run(); } catch (Exception ex) { Console.WriteLine($"info services desk: {what}: {Threw(ex)}"); ok = false; }
                Console.WriteLine($"{(ok ? "ok  " : "FAIL")} services desk: {what}");
                if (!ok) fail++;
            }
            live.ConfirmUnlock = null; live.ConfirmCall = null;
            try { ping.Kill(); } catch (Exception) { }
            File.Delete(log);
        }
        // A cursor from an events answer. An error answer (a lab VM, a second self-test in a row: 502 failed "Quota violation")
        // has none: the step FAILs with that answer instead of the self-test crashing (NullReferenceException).
        static long Cursor(JsonNode b) => b["cursor"] is JsonValue v ? (long)v : throw new InvalidDataException(b.ToJsonString());
        static string Threw(Exception ex) { var m = ex.Message; return $"{ex.GetType().Name}: {m[..Math.Min(300, m.Length)]}"; }
        // Events end to end: a process started now must arrive as created, then leave as deleted (WITHIN 2 polling).
        try
        {
            var sw = Stopwatch.StartNew();
            var (_, first) = await live.Handle("/api/events?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None);
            var cursor = Cursor(first);
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 4 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
            bool came = false, went = false;
            while (!(came && went) && sw.Elapsed < TimeSpan.FromSeconds(30))
            {
                var (_, b) = await live.Handle($"/api/events?ns=root%5Ccimv2&class=Win32_Process&since={cursor}", CancellationToken.None);
                cursor = Cursor(b);
                foreach (var e in b["events"]!.AsArray())
                    if (e!["i"]?["ProcessId"]?.ToJsonString() == p.Id.ToString(CultureInfo.InvariantCulture)) { if ((string?)e["t"] == "created") came = true; else went = true; }
            }
            Console.WriteLine($"{(came && went ? "ok  " : "FAIL")} events: ping.exe {p.Id} created={came} deleted={went} {sw.ElapsedMilliseconds}ms");
            if (!(came && went)) fail++;
        }
        catch (Exception ex) { Console.WriteLine($"FAIL events: ping.exe arrives and leaves: {Threw(ex)}"); fail++; }
        // Modifications, on user environment variables (registry writes, no broadcast): one changed twice between
        // two requests arrives once, with its last value; 101 changed at once turn modifications off (lost once, then none),
        // until a quiet ModQuiet or a client starting over.
        {
            var sw = Stopwatch.StartNew();
            live.ModQuiet = TimeSpan.FromSeconds(10);
            using var env = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Environment");
            var names = Enumerable.Range(0, 101).Select(i => $"CIMCITY_TEST_{i}").ToArray();
            const string ask = "/api/events?ns=root%5Ccimv2&class=Win32_Environment&modified=1";
            async Task<JsonNode> Since(long c) => (await live.Handle($"{ask}&since={c}", CancellationToken.None)).Item2;
            static int Mods(JsonNode b, string? name = null) => b["events"]!.AsArray().Count(e => (string?)e!["t"] == "modified" && (name == null || (string?)e["i"]?["Name"] == name));
            try
            {
                foreach (var n in names) env.SetValue(n, "a");
                var b = (await live.Handle(ask, CancellationToken.None)).Item2;
                var cursor = Cursor(b);
                await Task.Delay(3000);
                env.SetValue(names[0], "b"); await Task.Delay(3000);
                env.SetValue(names[0], "c"); await Task.Delay(3000);
                b = await Since(cursor);
                cursor = Cursor(b);
                var mine = b["events"]!.AsArray().Where(e => (string?)e!["t"] == "modified" && (string?)e["i"]?["Name"] == names[0]).ToList();
                var once = mine.Count == 1 && (string?)mine[0]!["i"]?["VariableValue"] == "c";
                Console.WriteLine($"{(once ? "ok  " : "FAIL")} modified: changed twice, arrives once with its last value ({mine.Count}) {sw.ElapsedMilliseconds}ms");
                if (!once) fail++;
                foreach (var n in names) env.SetValue(n, "d");
                bool lost = false; int most = 0;
                while (!lost && sw.Elapsed < TimeSpan.FromSeconds(45)) { b = await Since(cursor); cursor = Cursor(b); lost = (bool?)b["lost"] == true; most = Math.Max(most, Mods(b)); }
                env.SetValue(names[0], "e"); await Task.Delay(3000);
                b = await Since(cursor);
                var after = Mods(b, names[0]);
                var off = lost && most <= 100 && after == 0 && (bool?)b["modified"] == false;
                Console.WriteLine($"{(off ? "ok  " : "FAIL")} modified: 101 at once turn them off: lost={lost} most={most} after={after} modified={b["modified"]} {sw.ElapsedMilliseconds}ms");
                if (!off) fail++;
                // They come back after ModQuiet (10 s here) without another burst, answering lost once more; a change shows again.
                cursor = Cursor(b);
                await Task.Delay(live.ModQuiet);
                b = await Since(cursor); cursor = Cursor(b);
                var rearmed = (bool?)b["lost"] == true && (bool?)b["modified"] == true;
                env.SetValue(names[0], "h"); await Task.Delay(3000);
                b = await Since(cursor); cursor = Cursor(b);
                var back = rearmed && Mods(b, names[0]) == 1;
                Console.WriteLine($"{(back ? "ok  " : "FAIL")} modified: back after {live.ModQuiet.TotalSeconds} s without a burst: lost and on={rearmed}, then {Mods(b, names[0])} change {sw.ElapsedMilliseconds}ms");
                if (!back) fail++;
                // And at once for a client starting over (modified=1 without since) after another burst. The writes can straddle
                // two polls (99 + 2), so up to 3 bursts.
                lost = false;
                foreach (var v in new[] { "f", "g", "j" })
                {
                    if (lost) break;
                    foreach (var n in names) env.SetValue(n, v);
                    var until = sw.Elapsed + TimeSpan.FromSeconds(12);
                    while (!lost && sw.Elapsed < until) { b = await Since(cursor); cursor = Cursor(b); lost = (bool?)b["lost"] == true; }
                }
                b = (await live.Handle(ask, CancellationToken.None)).Item2;
                var over = lost && (bool?)b["modified"] == true;
                Console.WriteLine($"{(over ? "ok  " : "FAIL")} modified: back at once for a client starting over: off={lost} modified={b["modified"]} {sw.ElapsedMilliseconds}ms");
                if (!over) fail++;
                // Without modified=1 the one subscription still brings arrivals, and no modifications.
                const string plainAsk = "/api/events?ns=root%5Ccimv2&class=Win32_Environment";
                b = (await live.Handle(plainAsk, CancellationToken.None)).Item2;
                cursor = Cursor(b);
                env.SetValue(names[0], "k"); env.SetValue("CIMCITY_TEST_NEW", "x"); await Task.Delay(3000);
                b = (await live.Handle($"{plainAsk}&since={cursor}", CancellationToken.None)).Item2;
                var came = b["events"]!.AsArray().Any(e => (string?)e!["t"] == "created" && (string?)e["i"]?["Name"] == "CIMCITY_TEST_NEW");
                var plain = came && Mods(b) == 0 && b["modified"] == null;
                Console.WriteLine($"{(plain ? "ok  " : "FAIL")} events without modified=1: created={came} modified={Mods(b)} {sw.ElapsedMilliseconds}ms");
                if (!plain) fail++;
            }
            catch (Exception ex) { Console.WriteLine($"FAIL modified: {Threw(ex)} {sw.ElapsedMilliseconds}ms"); fail++; }
            finally { foreach (var n in names) env.DeleteValue(n, false); env.DeleteValue("CIMCITY_TEST_NEW", false); }
        }
        // Asks for several classes at once, as a page switching buildings can: never more than one subscription alive
        // (one __InstanceOperationEvent poll, with or without modified=1), and none once events stop.
        {
            var three = new[] { "Win32_Process", "Win32_Service", "Win32_Environment" };
            var asks = Enumerable.Range(0, 24).Select(i => live.Handle($"/api/events?ns=root%5Ccimv2&class={three[i % 3]}{(i % 2 == 0 ? "&modified=1" : "")}", CancellationToken.None)).ToArray();
            await Task.WhenAll(asks);
            var most = live.OpenSubscriptions;
            live.StopEvents();
            var ok = most <= 1 && live.OpenSubscriptions == 0;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} events: 24 interleaved asks leave {most} subscriptions (at most 1), {live.OpenSubscriptions} after stopping");
            if (!ok) fail++;
        }
        // Activity: a budget of watched classes, counts and no rows, refusals by code, and nothing left running.
        {
            const string cv = "root%5Ccimv2%7C";
            var bad = new[] { "watch=nobar", "watch=root%5Cnope%7CWin32_Process", "watch=" + string.Join(",", Enumerable.Range(0, 7).Select(i => $"{cv}Win32_Cls{i}")), "schema=root%5Cnope" };
            var codes = new List<string>();
            foreach (var w in bad) { var (st, b) = await live.Handle("/api/activity?" + w, CancellationToken.None); codes.Add($"{st} {(string?)b["code"]}"); }
            var refusals = (await live.Handle($"/api/activity?watch={cv}Win32_Product,{cv}Win32_Environment&schema=root%5Ccimv2", CancellationToken.None)).Item2;
            var okBad = codes.SequenceEqual(["400 bad_param", "400 ns_not_allowed", "400 bad_param", "400 ns_not_allowed"]) && (string?)refusals["refused"]?[@"root\cimv2|Win32_Product"] == "skipped";
            Console.WriteLine($"{(okBad ? "ok  " : "FAIL")} activity: bad asks are refused by code ({string.Join(", ", codes)}), a skipped class is `skipped`");
            if (!okBad) fail++;
            using var env = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Environment");
            var ask = $"/api/activity?watch={cv}Win32_Environment&schema=root%5Ccimv2";
            var seen = 0; double most = 0; var schemaSeen = new List<string>();
            try
            {
                var until = DateTime.UtcNow.AddSeconds(30);
                for (var i = 0; DateTime.UtcNow < until && seen == 0; i++)
                {
                    env.SetValue("CIMCITY_TEST_ACT", i.ToString());
                    await Task.Delay(1500);
                    var b = (await live.Handle(ask, CancellationToken.None)).Item2;
                    var r = b["rates"]?[@"root\cimv2|Win32_Environment"];
                    if (r != null) seen = (int)r["c"]! + (int)r["d"]! + (int)r["m"]!;
                    most = Math.Max(most, live.ActOpen);
                    if (b["schema"] is not JsonArray sc || r?["i"] != null) { seen = -1; break; }
                    schemaSeen.AddRange(sc.Select(x => $"{x!["t"]} {x["class"]}"));
                }
            }
            finally { env.DeleteValue("CIMCITY_TEST_ACT", false); }
            // Over the budget: 8 classes, then 8 others, never more than 6 classes and 2 namespaces alive.
            foreach (var names in new[] { new[] { "Win32_Process", "Win32_Service", "Win32_Environment", "Win32_Share", "Win32_Group", "Win32_LogicalDisk" }, new[] { "Win32_Desktop", "Win32_Printer", "Win32_Registry", "Win32_Fan", "Win32_BIOS", "Win32_BaseBoard" } })
            {
                await live.Handle($"/api/activity?watch={string.Join(",", names.Select(n => cv + n))}&schema=root%5Ccimv2", CancellationToken.None);
                await Task.Delay(4000);
                most = Math.Max(most, live.ActOpen);
            }
            live.StopEvents();
            // A subscription still opening when StopEvents runs closes a moment later: wait for it, up to 5 s, rather than race it.
            for (var w = 0; w < 50 && (live.ActOpen != 0 || live.OpenSubscriptions != 0); w++) await Task.Delay(100);
            var okAct = seen > 0 && most <= 8 && live.ActOpen == 0 && live.OpenSubscriptions == 0;
            Console.WriteLine($"{(okAct ? "ok  " : "FAIL")} activity: a changed variable counted ({seen}), at most {most} subscriptions (8), {live.ActOpen} after stopping");
            if (!okAct) fail++;
            // Not a pass or fail: class events only happen when something creates a class while this runs (the device round does).
            Console.WriteLine($"info activity: schema events seen: {(schemaSeen.Count == 0 ? "none" : string.Join(", ", schemaSeen))}");
        }
        // New namespaces: the list grows only through the host's own namespace event (Space), for plain names that answer and
        // were not in the list. Simulated here with an existing namespace the probe did not list (a real creation needs an elevated shell).
        {
            var bad = new[] { "", "__x", "a b", @"x\y", "1abc", "a.b", new string('a', 70), "cimv2" };
            var refused = bad.All(n => live.Space(n, true) == null);
            var (_, ask) = await live.Handle("/api/activity?spaces=1", CancellationToken.None);
            var shaped = ask["spaces"] is JsonArray;
            var refusedWatch = (string?)ask["refused"]?["spaces"];
            string? path = null; bool listed = false, read = false, twice = false, gone = false, skippedAll = false;
            var candidate = new[] { "Policy", "SecurityCenter2", "subscription" }.FirstOrDefault(n => !live.Listed(@"root\" + n) && live.Answers(@"root\" + n));
            if (candidate != null)
            {
                path = live.Space(candidate, true);
                async Task<JsonNode> Names() => (await live.Handle("/api/namespaces", CancellationToken.None)).Item2;
                listed = path != null && (await Names())["namespaces"]!.AsArray().Any(n => (string?)n!["name"] == path);
                read = path != null && (await live.Handle($"/api/classes?ns={Uri.EscapeDataString(path)}", CancellationToken.None)).Item1 == 200;
                twice = live.Space(candidate, true) == null;
                gone = live.Space(candidate, false) == path && !(await Names())["namespaces"]!.AsArray().Any(n => (string?)n!["name"] == path);
                skippedAll = (await live.Handle($"/api/classes?ns={Uri.EscapeDataString(path ?? "")}", CancellationToken.None)).Item2["code"]?.ToString() == "ns_not_allowed";
            }
            var ok = refused && shaped && (candidate == null || (listed && read && twice && gone && skippedAll));
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} spaces: odd names and a listed namespace are refused ({refused}), the answer has `spaces` ({shaped}); {(candidate == null ? "no spare namespace to add here" : $"added {path}: listed {listed}, read {read}, once {twice}; removed {gone}, refused after {skippedAll}")}");
            if (!ok) fail++;
            Console.WriteLine($"info spaces: watching root for new namespaces: {(refusedWatch ?? "started or starting")}");
            live.StopEvents();   // the namespace watch is a subscription too: the next check counts them
        }
        // A subscription that fails is answered again for 30 s without subscribing (no such class: notfound both times).
        {
            const string ask = "/api/events?ns=root%5Ccimv2&class=Win32_CimCityNoSuchClass";
            var (s1, b1) = await live.Handle(ask, CancellationToken.None);
            var cached = live.EventFailCached(@"root\cimv2", "win32_cimcitynosuchclass");
            var (s2, b2) = await live.Handle(ask, CancellationToken.None);
            // The namespace watch stopped above may still have been opening, and then closes a moment later: wait for it, up to 5 s.
            for (var w = 0; w < 50 && live.OpenSubscriptions != 0; w++) await Task.Delay(100);
            var ok = s1 == 404 && (string?)b1["code"] == "notfound" && cached && s2 == 404 && (string?)b2["code"] == "notfound" && live.OpenSubscriptions == 0;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} events: a failed subscription is remembered: {s1} {b1["code"]} {s2} {b2["code"]} cached={cached}, {live.OpenSubscriptions} subscriptions left");
            if (!ok) fail++;
        }
        // the events route has the host's backstop. With the subscribing semaphore held, as by an MI call that hangs, an
        // ask ends in 504 timeout after the limit (1 s here, then the 2 s grace), and events work again once it is free.
        {
            var sw = Stopwatch.StartNew();
            var usual = live.EventLimit;
            int s1;
            JsonNode b1;
            TimeSpan took;
            live.StopEvents();
            await live.subscribing.WaitAsync();
            // finally: a throw here must not leave the later cases with a 1 s limit or a held semaphore.
            try
            {
                live.EventLimit = TimeSpan.FromSeconds(1);
                (s1, b1) = await live.Handle("/api/events?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None);
                took = sw.Elapsed;
            }
            finally
            {
                live.EventLimit = usual;
                live.subscribing.Release();
            }
            var (s2, _) = await live.Handle("/api/events?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None);
            live.StopEvents();
            var ok = s1 == 504 && (string?)b1["code"] == "timeout" && took < TimeSpan.FromSeconds(10) && s2 == 200 && live.OpenSubscriptions == 0;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} events: with the subscribing semaphore held an ask ends in {s1} after {took.TotalSeconds:0.0} s, and the next one answers {s2}");
            if (!ok) fail++;
        }
        // Traffic end to end: this process busy on every core makes Win32_Process glow (load 50+) and lists it.
        {
            var sw = Stopwatch.StartNew();
            var stop = false;
            var spin = Enumerable.Range(0, Environment.ProcessorCount).Select(_ => new Thread(() => { while (!Volatile.Read(ref stop)) { } }) { IsBackground = true }).ToList();
            spin.ForEach(t => t.Start());
            double load = 0, mine = 0;
            while (!(load >= 50 && mine >= 20) && sw.Elapsed < TimeSpan.FromSeconds(15))
            {
                await Task.Delay(1000);
                var (_, b) = await live.Handle("/api/traffic", CancellationToken.None);
                var p = b["perf"]?["Win32_Process"];
                load = (double?)p?["load"] ?? 0;
                mine = p?["top"]?.AsArray().Where(t => (int?)t!["pid"] == Environment.ProcessId).Select(t => (double)t!["value"]!).FirstOrDefault() ?? 0;
            }
            Volatile.Write(ref stop, true);
            var ok = load >= 50 && mine >= 20;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} traffic: Win32_Process load={load} this process={mine}% {sw.ElapsedMilliseconds}ms");
            if (!ok) fail++;
        }
        // a site read that fails is an error entry, not a missing one (no such site here: notfound for both).
        {
            var perf = new JsonObject();
            live.SiteTraffic(@"root\SMS\site_ZZZ", perf, CancellationToken.None);
            var ok = perf.Count == 2 && perf.All(e => (string?)e.Value!["error"]?["code"] == "notfound" && e.Value["load"] == null);
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} traffic: a site read that fails is an error entry {perf.ToJsonString()}");
            if (!ok) fail++;
        }
        // A session without root\cimv2: no traffic capability and no route, unless this machine has a Configuration
        // Manager site (the app serves it whatever the list), and then only the site's sections.
        {
            var other = new LiveHost([@"root\StandardCimv2"]);
            var (_, info) = await other.Handle("/api/namespaces", CancellationToken.None);
            var (status, body) = await other.Handle("/api/traffic", CancellationToken.None);
            var site = info["namespaces"]!.AsArray().Any(n => ((string)n!["name"]!).StartsWith(@"root\SMS\site_", StringComparison.OrdinalIgnoreCase));
            var offered = info["capabilities"]!.AsArray().Any(c => (string?)c == "traffic");
            var ok = site ? offered && status == 200 && body["perf"]!.AsObject().All(e => e.Key.StartsWith(@"root\SMS\site_", StringComparison.OrdinalIgnoreCase))
                          : !offered && status == 404 && (string?)body["code"] == "not_found";
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} traffic without root\\cimv2 (site here: {site}): {status} {(string?)body["code"]}");
            if (!ok) fail++;
        }
        // The elevated check: CIMCITY_TEST_WATCH_SEC=n keeps asking for class and namespace events for n seconds (at most 300), so
        // someone with an elevated shell can create and delete a class and a namespace while it listens (tests/elevated-events.ps1).
        // With CIMCITY_TEST_EXPECT=1 the check fails unless a class and a namespace were each seen created and deleted, and the new
        // namespace was listed and readable while it stood.
        if (int.TryParse(Environment.GetEnvironmentVariable("CIMCITY_TEST_WATCH_SEC"), out var watchSec) && watchSec > 0)
        {
            var seen = new List<string>(); var spaces = new List<string>(); string? refusedSpaces = null, refusedSchema = null; var nsRead = new List<string>();
            Console.WriteLine($"WATCH READY {DateTime.Now:HH:mm:ss}: asking for class and namespace events for {Math.Min(watchSec, 300)} s");
            var end = DateTime.UtcNow.AddSeconds(Math.Min(watchSec, 300));
            while (DateTime.UtcNow < end)
            {
                var (_, b) = await live.Handle("/api/activity?schema=root%5Ccimv2&spaces=1", CancellationToken.None);
                refusedSpaces ??= (string?)b["refused"]?["spaces"]; refusedSchema ??= (string?)b["refused"]?[@"schema|root\cimv2"];
                foreach (var e in b["schema"]!.AsArray()) { var line = $"class {e!["t"]} {e["class"]}"; seen.Add(line); Console.WriteLine($"info watch {DateTime.Now:HH:mm:ss.fff}: {line}"); }
                foreach (var e in b["spaces"]!.AsArray())
                {
                    var path = (string?)e!["ns"] ?? "";
                    var line = $"namespace {e["t"]} {path}"; spaces.Add(line);
                    if ((string?)e["t"] == "created")
                    {
                        var names = (await live.Handle("/api/namespaces", CancellationToken.None)).Item2["namespaces"]!.AsArray();
                        var listed = names.Any(n => (string?)n!["name"] == path);
                        var st = (await live.Handle($"/api/classes?ns={Uri.EscapeDataString(path)}", CancellationToken.None)).Item1;
                        nsRead.Add($"{path} listed={listed} classes={st}");
                        line += $" (listed {listed}, /api/classes {st})";
                    }
                    Console.WriteLine($"info watch {DateTime.Now:HH:mm:ss.fff}: {line}");
                }
                await Task.Delay(1000);
            }
            live.StopEvents();
            Console.WriteLine($"info watch: refused for namespaces: {refusedSpaces ?? "no"}; for classes: {refusedSchema ?? "no"}");
            if (Environment.GetEnvironmentVariable("CIMCITY_TEST_EXPECT") == "1")
            {
                var okW = seen.Any(x => x.StartsWith("class created")) && seen.Any(x => x.StartsWith("class deleted")) && spaces.Any(x => x.StartsWith("namespace created")) && spaces.Any(x => x.StartsWith("namespace deleted"))
                          && nsRead.Count > 0 && nsRead.All(x => x.Contains("listed=True") && x.EndsWith("classes=200"));
                Console.WriteLine($"{(okW ? "ok  " : "FAIL")} watch: class and namespace events seen ({seen.Count} class, {spaces.Count} namespace); a new namespace was listed and readable: {string.Join("; ", nsRead)}");
                if (!okW) fail++;
            }
        }
        // The City Gate (#4): which names it takes, an unknown machine, and this machine opened by name as another one. A
        // runner may refuse or not run WinRM, so this machine by name is info, not a pass or fail; when it opens, it must be read-only.
        {
            var names = new[] { "CM01", "cm01.lab.local", "10.0.0.5", "a-b" }.All(n => LiveHost.MachineName.IsMatch(n))
                        && !new[] { "", "a b", "x;y", "-a", @"a\b", "a..b", "http://x", new string('a', 64), "a\n", "a." }.Any(n => LiveHost.MachineName.IsMatch(n));
            Console.WriteLine($"{(names ? "ok  " : "FAIL")} the City Gate takes computer names and IPv4 addresses, nothing else");
            if (!names) fail++;
            // The prompt's buffer, packed as CredUI packs it, comes back as domain, user and the whole password.
            var trip = Credentials.RoundTrip(@"LAB\ada", "pä55 wörd!") is ("LAB", "ada", "pä55 wörd!") && Credentials.RoundTrip("ada@lab.local", "x") is ("", "ada@lab.local", "x");
            Console.WriteLine($"{(trip ? "ok  " : "FAIL")} a credential from the Windows prompt unpacks to domain, user and password");
            if (!trip) fail++;
            var sw = Stopwatch.StartNew();
            var (none, p) = await Task.Run(() => LiveHost.Connect("cimcity-nosuch.invalid", null));
            // In a domain WinRM looks the name up and says it can't be found; outside one (a hosted runner) it refuses for TrustedHosts first.
            var why = (string?)p.Item2["detail"] ?? "";
            var unk = none == null && (string?)p.Item2["code"] == "unreachable" && (why.Contains("can't find") || why.Contains("TrustedHosts list")) && sw.Elapsed < TimeSpan.FromSeconds(40);
            Console.WriteLine($"{(unk ? "ok  " : "FAIL")} an unknown machine is unreachable, said as a name or TrustedHosts, in {sw.ElapsedMilliseconds} ms: {(string?)p.Item2?["code"]} {((string?)p.Item2?["detail"])?.ReplaceLineEndings(" ")}");
            if (!unk) fail++;
            sw.Restart();
            var (me, mp) = await Task.Run(() => LiveHost.Connect(Environment.MachineName, null));
            if (me == null) Console.WriteLine($"info this machine by name didn't open ({(string?)mp.Item2["code"]}, {sw.ElapsedMilliseconds} ms): {((string?)mp.Item2["detail"])?.ReplaceLineEndings(" ")}");
            else
            {
                var (_, info) = await me.Handle("/api/namespaces", CancellationToken.None);
                var (us, ub) = await me.Handle("/api/unlock?on=1", CancellationToken.None);
                var (cs, cb) = await me.Handle("/api/count?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None);
                var ok = (string?)info["machine"] == Environment.MachineName && (bool?)info["remote"] == true
                         && !info["capabilities"]!.AsArray().Any(c => (string?)c == "invoke") && info["namespaces"]!.AsArray().Any(n => (string?)n!["name"] == @"root\cimv2")
                         && us == 403 && (string?)ub["code"] == "locked" && !me.Unlocked && cs == 200 && (int)cb["c"]! > 0;
                Console.WriteLine($"{(ok ? "ok  " : "FAIL")} this machine by name opens over {me.Transport} in {sw.ElapsedMilliseconds} ms, reads, and keeps the Services desk shut");
                if (!ok) fail++;
                // The class list over that transport says the same as the local one: superclass, abstract, association, skip, keys.
                // Those come from qualifiers, which a transport could drop; skip by provider keeps Windows Installer unread there too.
                static Dictionary<string, string> Flags(JsonNode b) => b["classes"]!.AsArray().ToDictionary(c => (string)c!["n"]!,
                    c => $"{c!["s"]}|{c["a"]}|{c["as"]}|{c["skip"]}|{string.Join(",", c["p"]!.AsArray().Where(x => (bool?)x!["k"] == true).Select(x => (string?)x!["n"]))}");
                sw.Restart();
                var (rs, rb) = await me.Handle("/api/classes?ns=root%5Ccimv2", CancellationToken.None);
                var took = sw.ElapsedMilliseconds;
                var (_, lb) = await live.Handle("/api/classes?ns=root%5Ccimv2", CancellationToken.None);
                var (rf, lf) = rs == 200 ? (Flags(rb), Flags(lb)) : ([], Flags(lb));
                // On one side only: the costly performance classes (Win32_Perf*_Costly) come and go between reads, and are on the skip list anyway.
                var differ = lf.Where(e => rf.TryGetValue(e.Key, out var v) ? v != e.Value : e.Value.Split('|')[3] != "true").Select(e => e.Key)
                               .Concat(rf.Where(e => !lf.ContainsKey(e.Key) && e.Value.Split('|')[3] != "true").Select(e => e.Key)).ToList();
                var (ss, sb) = await me.Handle("/api/count?ns=root%5Ccimv2&class=Win32_SoftwareFeature", CancellationToken.None);
                var same = rs == 200 && differ.Count == 0 && ss == 422 && (string?)sb["code"] == "skipped";
                Console.WriteLine($"{(same ? "ok  " : "FAIL")} over {me.Transport} root\\cimv2's {rf.Count} classes ({took} ms) have the local flags and keys, and Win32_SoftwareFeature is skipped {differ.Count} {string.Join(" ", differ.Take(3).Select(n => $"{n}: {lf.GetValueOrDefault(n)} / {rf.GetValueOrDefault(n)}"))}");
                if (!same) fail++;
                var (es, eb) = await me.Handle("/api/events?ns=root%5Ccimv2&class=Win32_Process", CancellationToken.None);
                var (ts, tb) = await me.Handle("/api/traffic", CancellationToken.None);
                var evOk = es == 200 && eb["cursor"] is JsonValue && ts == 200 && tb["perf"]?["Win32_Processor"]?["load"] is JsonValue;
                Console.WriteLine($"{(evOk ? "ok  " : "FAIL")} over {me.Transport} events and traffic answer: {es} {ts}");
                if (!evOk) fail++;
                me.Close();
            }
        }
        // Cancel the subscription and close the session, which waits for its operations to end, so WMI doesn't still count
        // this run's subscription against the user when the next run starts (a lab VM: a second run in a row got Quota violation).
        live.Close();
        Console.WriteLine(fail == 0 ? "selftest ok" : $"selftest: {fail} failed");
        return fail == 0 ? 0 : 1;
    }
}

sealed class MainForm : Form
{
    // .example, not .local: .local names wait on mDNS before WebView2 maps them.
    const string Origin = "https://cimcity.example/";
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    // The machine shown: this PC at the start; the City Gate (/api/connect) swaps in a host for another one.
    LiveHost live = new();
    bool connecting;
    readonly CancellationTokenSource closing = new();

    public MainForm()
    {
        Text = "CimCity";
        ClientSize = new Size(1280, 800);
        // The default data folder is next to the exe, which isn't writable under Program Files.
        web.CreationProperties = new CoreWebView2CreationProperties
        {
            UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CimCity", "WebView2"),
            // No browser arguments of our own. Benchmarking with Chromium flags (docs/map-context.md) uses the
            // variable WebView2 itself reads, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS, in an unelevated run (DropWebView2Env).
        };
        Controls.Add(web);
        Wire(live);
        Load += async (_, _) =>
        {
            try { await StartAsync(); }
            catch (Exception ex)
            {
                if (closing.IsCancellationRequested) return;   // closed while starting: nothing to report
                MessageBox.Show(this, "CimCity couldn't start.\n\n" + ex.Message, "CimCity");
                Close();
            }
        };
        // Off the UI thread, and for 2 s at most: cancelling an MI operation can block, and the window must still close.
        // The wait gives the cancel time to reach WMI before the process ends.
        FormClosing += (_, _) => { closing.Cancel(); var l = live; Task.Run(l.StopEvents).Wait(TimeSpan.FromSeconds(2)); };
    }

    void Wire(LiveHost host)
    {
        // Unlocking the Services desk asks here, in the app's own dialog, not in the page: a script in the page can't say yes.
        host.ConfirmUnlock = () => Invoke(() => MessageBox.Show(this,
            "Unlock the Services desk for this session?\n\nCimCity will be able to call CIM methods on this machine, such as stopping a service. " +
            "Each call still asks first, and is written to %LOCALAPPDATA%\\CimCity\\invoke.log. Closing CimCity locks it again.",
            "CimCity", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes);
        // And every call asks here, on the UI thread, after the host's checks: the page only sends the request.
        host.ConfirmCall = text => Invoke(() => MessageBox.Show(this, text, "CimCity: call a method?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes);
    }

    // The City Gate: /api/connect?machine=<name> opens another machine, an empty name this PC again. The name comes from the
    // page, so the app asks first, in its own dialog, before it signs in anywhere as the user. A password is only ever typed
    // into the Windows credential prompt, never into the page, and is kept in memory for that machine's session only.
    async Task<(int, JsonNode)> Connect(string path)
    {
        var q = HttpUtility.ParseQueryString(path.Split('?', 2) is [_, var qs] ? qs : "");
        var name = (q["machine"] ?? "").Trim();
        if (q.GetValues("machine")?.Length > 1 || name.Length > 0 && !LiveHost.MachineName.IsMatch(name))
            return LiveHost.Refuse("bad_param", "machine must be a computer name or an IPv4 address.");
        if (connecting) return LiveHost.Refuse("bad_param", "Another machine is being opened.");
        connecting = true;
        try
        {
            LiveHost next;
            if (name.Length == 0) next = new LiveHost();
            else
            {
                if (MessageBox.Show(this, $"Open {name} in CimCity?\n\nCimCity will sign in to {name} as {WindowsIdentity.GetCurrent().Name} and read its CIM classes, read-only. " +
                        "The Services desk stays on this PC.", "CimCity: open another machine?", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return LiveHost.Refuse("declined", $"Opening {name} wasn't confirmed in the app.");
                var (host, problem) = await Task.Run(() => LiveHost.Connect(name, null));
                if (host == null && (string?)problem.Item2["code"] == "denied" && Credentials.Ask(this, name) is { } cred)
                    (host, problem) = await Task.Run(() => LiveHost.Connect(name, cred));
                if (host == null) return problem;
                next = host;
            }
            if (closing.IsCancellationRequested || IsDisposed) { _ = Task.Run(next.Close); return LiveHost.Refuse("declined", "The app is closing."); }
            var old = live;
            Wire(next);
            live = next;
            _ = Task.Run(old.Close);   // waits for the old session's operations: never on the UI thread
            return (200, new JsonObject { ["machine"] = next.Computer ?? Environment.MachineName });
        }
        finally { connecting = false; }
    }

    // The page is served from web\ next to the exe; a copy of the exe alone has nothing to show.
    internal static bool WebFolderOk(string baseDir) => File.Exists(Path.Combine(baseDir, "web", "learn", "index.html"));

    // The one gate: a URI is ours when it starts with Origin, trailing slash included, so https://cimcity.example.evil.test/
    // is not. Exact case: WebView2 reports URIs as Chromium writes them, with the scheme and the host in lower case.
    internal static bool Ours(string uri) => uri.StartsWith(Origin, StringComparison.Ordinal);

    async Task StartAsync()
    {
        if (!WebFolderOk(AppContext.BaseDirectory))
        {
            MessageBox.Show(this, "CimCity needs the web folder that came with it.\n\nKeep the web folder next to CimCity.Desktop.exe.", "CimCity");
            Close();
            return;
        }
        try { await web.EnsureCoreWebView2Async(); }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(this, "CimCity needs the Microsoft Edge WebView2 Runtime (preinstalled on Windows 11).\n\nGet it from https://go.microsoft.com/fwlink/p/?LinkId=2124703", "CimCity");
            Close();
            return;
        }
        var core = web.CoreWebView2;
        // The map owns zoom: no WebView page zoom (Ctrl +/-/0, Ctrl+scroll) or touch pinch-zoom, so those reach the page.
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;
        web.ZoomFactor = 1;
#if !DEBUG
        // A release build has no DevTools (F12, Inspect) and no browser context menu.
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
#endif
        core.SetVirtualHostNameToFolderMapping("cimcity.example", Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.DenyCors);
        // This window only ever shows the page: every other navigation is cancelled, whatever its scheme. Docs and
        // GitHub links open in the user's browser, and only from a user's click or key, so a script can't send data out
        // by setting location or opening a window. A new window for one of our own pages (Ctrl, Shift or middle click
        // on a city link) shows in this window: the default browser can't load https://cimcity.example/.
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (!e.IsUserInitiated) return;
            if (Ours(e.Uri)) core.Navigate(e.Uri); else OpenExternal(e.Uri);
        };
        core.NavigationStarting += (_, e) =>
        {
            if (Ours(e.Uri)) return;
            e.Cancel = true;
            if (e.IsUserInitiated) OpenExternal(e.Uri);
        };
        core.WebMessageReceived += OnMessage;
        core.Navigate(Origin + "learn/index.html");
    }

    static void OpenExternal(string uri)
    {
        if (Uri.TryCreate(uri, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
    }

    async void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Ours(e.Source)) return;   // only our page may read CIM
        JsonNode id;
        string path;
        try
        {
            var m = JsonNode.Parse(e.WebMessageAsJson)!;
            id = m["id"]!.DeepClone();
            path = (string)m["path"]!;
        }
        catch (Exception) { return; }   // not a bridge request
        var (status, body) = path.Split('?')[0] == "/api/connect" ? await Connect(path) : await live.Handle(path, closing.Token);   // CIM runs off the UI thread
        if (closing.IsCancellationRequested || IsDisposed) return;
        try { web.CoreWebView2.PostWebMessageAsJson(new JsonObject { ["id"] = id, ["status"] = status, ["body"] = body }.ToJsonString()); }
        catch (Exception) { /* window closing */ }
    }
}

// The live contract (docs/live-contract.md) minus the HTTP gate: no Host, method or token checks, because
// requests arrive in-process from our own page, not over a socket. Rules mirror web/CimShared.ps1.
sealed class LiveHost
{
    const int TimeoutSec = 5, ClassTimeoutSec = 10, MaxInstances = 200, CountCap = 5000, GraceSec = 2;
    // A class list over the network: root\cimv2 took 2.7 s over WinRM to this machine, against 0.45 s locally.
    int ClassSec => Computer == null ? ClassTimeoutSec : 30;
    const int SiteTrafficSec = 30;
    // A method call gets longer than a read: a service's stop request, a client action.
    const int InvokeSec = 30;
    static readonly string[] Namespaces = [@"root\cimv2", @"root\StandardCimv2", @"root\wmi", @"root\Microsoft\Windows\Storage", @"root\ccm\ClientSDK", @"root\ccm\Policy\Machine\ActualConfig", @"root\ccm\InvAgt", @"root\dcim\sysman"];
    // hostVersion in /api/namespaces: <Version> in the csproj (the tag on a release build), then "+" and the first 7
    // characters of the commit when the build knows it: 0.9.0+abc1234.
    static readonly string HostVersion = Regex.Replace(
        System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(LiveHost).Assembly)?.InformationalVersion ?? "0.0.0",
        @"(?<=\+[0-9a-f]{7})[0-9a-f]+$", "");
    static readonly string[] Landmarks = ["Win32_Process", "Win32_Service", "Win32_LogicalDisk", "Win32_NetworkAdapter", "Win32_Processor", "Win32_UserAccount"];
    // Same as $skipInstances and $filters in CimShared.ps1.
    static readonly Regex Skip = new(@"^(Win32_Product|CIM_DataFile|CIM_Directory|Win32_Directory|CIM_LogicalFile|Win32_ShortcutFile|" +
                                     @"Win32_CodecFile|Win32_NTLogEvent|Win32_ReliabilityRecords|Win32_Perf.*|SMS_StatusMessage|SMS_StatMsg.*|SMS_StatInsStr|SMS_StatAttr|__.*)$", RegexOptions.IgnoreCase);
    // $skipProviders in CimShared.ps1: the Windows Installer provider checks and reconfigures every installed product when any of its classes is read.
    static readonly Regex SkipProvider = new(@"^(MSIProv)$", RegexOptions.IgnoreCase);
    // $skipByKey in CimShared.ps1, the same names (build.py --self-check compares them): listed and counted, but never read one
    // resident at a time or filtered. GetInstance by key on SMS_SupportedPlatformsOfflineServicing makes the SMS Provider fetch
    // SMS_OSDeploymentKitSupportedPlatforms with the same keys, hit an access violation and take its WmiPrvSE process down.
    static readonly HashSet<string> SkipByKey = new(StringComparer.OrdinalIgnoreCase) { "SMS_SupportedPlatformsOfflineServicing", "SMS_OSDeploymentKitSupportedPlatforms" };
    static readonly Dictionary<string, string> Filters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Win32_Account"] = "LocalAccount=TRUE", ["Win32_UserAccount"] = "LocalAccount=TRUE", ["Win32_Group"] = "LocalAccount=TRUE",
    };
    static readonly Regex ClassName = new(@"^[A-Za-z_][A-Za-z0-9_]*\z");
    // What a Boolean or integer may look like as text, the same in both hosts: true or false, or an optional minus and 1 to 20 digits.
    static readonly Regex Scalar = new(@"^(true|false|-?\d{1,20})\z", RegexOptions.IgnoreCase);
    static readonly Regex SiteCode = new(@"^[A-Za-z0-9]{3}\z");
    static readonly Dictionary<string, (int status, string title)> Problems = new()
    {
        ["missing_param"] = (400, "Missing parameter"), ["bad_class"] = (400, "Bad class name"), ["bad_param"] = (400, "Bad parameter"), ["ns_not_allowed"] = (400, "Namespace not allowed"),
        ["denied"] = (403, "Access denied"), ["notfound"] = (404, "Class, namespace or resident not found"), ["not_found"] = (404, "Not found"),
        ["skipped"] = (422, "Class not read live"), ["unsupported"] = (502, "Not supported by the provider"), ["failed"] = (502, "CIM read failed"), ["timeout"] = (504, "CIM operation timed out"),
        ["internal"] = (500, "Internal error"), ["unreachable"] = (502, "Machine not reachable"), ["locked"] = (403, "Services desk locked"), ["declined"] = (403, "Call declined"),
    };
    static readonly JsonSerializerOptions Json = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    readonly CimSession session;
    // The Services desk (/api/invoke) answers only while Unlocked, which only /api/unlock sets, and only to true when
    // ConfirmUnlock says yes (MainForm: the app's own Yes/No; null refuses). Never written to disk.
    internal volatile bool Unlocked;
    internal Func<bool>? ConfirmUnlock;
    // Every call asks too: the text names the namespace, class, method, instance and parameters, with the same call in
    // PowerShell. MainForm shows it in a Yes/No (No by default); the self-test answers in-process; null declines every call.
    internal Func<string, bool>? ConfirmCall;
    // Every call that reaches CIM is one JSON line here, beside the WebView2 folder. The self-test points it at a temp file.
    internal string InvokeLog = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CimCity", "invoke.log");
    readonly object logLock = new();
    // Events subscribe on their own session, as Register-CimIndicationEvent does (one per subscription), not on the one
    // background counts share 6 at a time. On a lab site, SMS_ComponentSummarizer events failed with Quota violation in the app
    // and worked in the PowerShell -ConfigMgr host.
    readonly CimSession eventSession;
    readonly ConcurrentDictionary<string, JsonNode> classCache = new(StringComparer.OrdinalIgnoreCase);
    // Per namespace: class -> why it is never read live (SkipReason), null when it can be; filled with the class list
    // so counts and instance reads don't read the class again.
    readonly ConcurrentDictionary<string, Dictionary<string, string?>> unreadable = new(StringComparer.OrdinalIgnoreCase);
    // "ns|class" -> the problem a count got (failed, unsupported, notfound, timeout): asked again, it answers at once.
    readonly ConcurrentDictionary<string, (int, JsonNode)> countFail = new(StringComparer.OrdinalIgnoreCase);
    // Per namespace: classes that have subclasses. A filtered read is a query, which reads subclasses too, so it is
    // refused for these: a parent must never reach a skip-list class (CIM_Product -> Win32_Product).
    readonly ConcurrentDictionary<string, HashSet<string>> parents = new(StringComparer.OrdinalIgnoreCase);
    // $keyCrash in CimShared.ps1: "ns|class" whose read by key or filtered read answered 0x00040004 this session.
    readonly ConcurrentDictionary<string, bool> keyCrash = new(StringComparer.OrdinalIgnoreCase);
    // Site namespace -> its traffic sections and when they were read.
    readonly ConcurrentDictionary<string, (DateTime at, JsonObject perf)> siteTraffic = new(StringComparer.OrdinalIgnoreCase);
    readonly string[] wanted;
    readonly Task<string[]> allowed;
    // Namespaces created while the app runs: added to the list only from this host's own __NamespaceCreationEvent on root,
    // never from a name a page sends, and only when the namespace answers and was not in the list. At most MaxNewSpaces.
    readonly ConcurrentDictionary<string, byte> newSpaces = new(StringComparer.OrdinalIgnoreCase);
    const int MaxNewSpaces = 20;
    static readonly Regex SpaceName = new(@"^[A-Za-z][A-Za-z0-9_]{0,63}\z");
    string[] Allowed(string[] probed) => newSpaces.IsEmpty ? probed : [.. probed, .. newSpaces.Keys.Where(n => !probed.Contains(n, StringComparer.OrdinalIgnoreCase))];

    // Remote: the machine this host reads, by the name the user typed, and how (WinRM or DCOM); null for this PC.
    internal readonly string? Computer;
    internal readonly string Transport = "local";

    public LiveHost(string[]? namespaces = null, string? computer = null, CimSessionOptions? options = null, string? transport = null)
    {
        wanted = namespaces ?? Namespaces;
        Computer = computer;
        if (transport != null) Transport = transport;
        session = CimSession.Create(computer, options);
        eventSession = CimSession.Create(computer, options);
        actSession = CimSession.Create(computer, options);
        allowed = Task.Run(Probe);
        idle = new System.Threading.Timer(_ => { bool stale; lock (evLock) stale = watchKey != null && DateTime.UtcNow - watchLast > TimeSpan.FromSeconds(30); if (stale) StopWatch(); ActIdle(); },
                         null, 10_000, 10_000);
    }

    // A machine name as the City Gate takes it: a DNS name or an IPv4 address, nothing a session string could carry.
    internal static readonly Regex MachineName = new(@"^(?=.{1,253}\z)[A-Za-z0-9](?:[A-Za-z0-9-]{0,62})(?:\.[A-Za-z0-9-]{1,63})*\z");
    const int ConnectSec = 15;

    // Opens another machine: WinRM first (the default for CIM), then DCOM, each checked with one class read of root\cimv2
    // before a host is made. Returns the host, or a problem: denied (the caller may ask for credentials and try again) or
    // unreachable, with what each transport answered. Blocks for up to about 2 x ConnectSec: call it off the UI thread.
    internal static (LiveHost? host, (int, JsonNode) problem) Connect(string computer, CimCredential? cred)
    {
        var tried = new List<string>();
        bool unknownName = false, untrusted = false;
        foreach (var (name, o) in new (string, CimSessionOptions)[] { ("WinRM", new WSManSessionOptions()), ("DCOM", new DComSessionOptions()) })
        {
            if (cred != null) o.AddDestinationCredentials(cred);
            try
            {
                using (var s = CimSession.Create(computer, o))
                using (var op = Opts(ConnectSec, CancellationToken.None))
                using (s.GetClass(@"root\cimv2", "__SystemClass", op)) { }
                return (new LiveHost(computer: computer, options: o, transport: name), default);
            }
            catch (Exception ex)
            {
                var hr = Hr(ex);
                // DCOM says a wrong account or password as ERROR_LOGON_FAILURE (0x8007052E); WinRM as access denied.
                if (Cim(ex) is { } ce && (Code((int)ce.NativeErrorCode, hr) == "denied" || hr == 0x8007052E))
                    return (null, Problem("denied", $"{computer} refused this account ({name}). Remote WMI needs an administrator of {computer}, or a member of its Remote Management Users group for WinRM."));
                unknownName |= hr == 0x803381B9;   // WinRM: the name can't be resolved
                untrusted |= hr == 0x803380E4;     // WinRM on a PC outside a domain: only TrustedHosts, before the name is even looked up
                tried.Add($"{name}: {ex.Message.Trim()} (0x{hr:X8})");
            }
        }
        return (null, Problem("unreachable", unknownName ? $"CimCity can't find a machine called {computer}. Check the name."
            : untrusted ? $"This PC isn't in a domain, so WinRM only opens machines in its TrustedHosts list, and DCOM didn't answer either. As administrator, add {computer} with Set-Item WSMan:\\localhost\\Client\\TrustedHosts -Value {computer} -Concatenate, then try again.\n\n" + string.Join("\n", tried)
            : $"Neither WinRM nor DCOM answered on {computer}. On {computer}, turn on WinRM (winrm quickconfig, as administrator), or allow Windows Management Instrumentation (WMI-In) in its firewall.\n\n" + string.Join("\n", tried)));
    }

    // Startup probe: namespaces that answer form the session allowlist. On a Configuration Manager site server or
    // SMS Provider machine that includes root\SMS and the local site's namespace, found as Get-CimCitySiteNamespace
    // in CimShared.ps1 finds it. No provider here, or no access to root\SMS: the list is what it was without it.
    string[] Probe()
    {
        bool Answers(string ns)
        {
            try
            {
                using var opts = Opts(Computer == null ? 2 : TimeoutSec, CancellationToken.None);
                using var cc = session.GetClass(ns, "__SystemClass", opts);
                return true;
            }
            catch (Exception) { return false; }
        }
        var ok = wanted.Where(Answers).ToList();
        try
        {
            using var opts = Opts(TimeoutSec, CancellationToken.None);
            using var loc = session.QueryInstances(@"root\SMS", "WQL", "SELECT * FROM SMS_ProviderLocation WHERE ProviderForLocalSite=TRUE", opts).FirstOrDefault();
            if (loc?.CimInstanceProperties["SiteCode"]?.Value is string code && SiteCode.IsMatch(code))
            {
                ok.AddRange(new[] { @"root\SMS", @"root\SMS\site_" + code }.Where(n => !ok.Contains(n, StringComparer.OrdinalIgnoreCase) && Answers(n)));
                siteRole = Computer != null || SiteRole();   // the group is on that machine: not told from here
                if (!siteRole) Console.Error.WriteLine(NoSiteRole);
            }
        }
        catch (Exception) { }
        return [.. ok];
    }

    // Test-CimCitySiteRole in CimShared.ps1: the site puts every administrative user in the local SMS Admins group, and an
    // account without a role is not refused on the SMS Provider machine, it sees a site with almost no residents. True when it
    // can't be told. The page gets siteRole: false in /api/namespaces. group: another group, so the self-test can check a
    // group the account is in and one it isn't, without a site or a role-less account.
    volatile bool siteRole = true;
    // $noSiteRole in CimShared.ps1: the line on stderr when siteRole is false.
    const string NoSiteRole = "This account isn't in the SMS Admins group on this machine, so it probably has no role in Configuration Manager. Most buildings will be empty: the SMS Provider answers, but only a few of its metadata classes, such as SMS_AdminRole and SMS_AvailableOperation, have residents.";
    internal static bool SiteRole(string group = "SMS Admins")
    {
        try { return WindowsIdentity.GetCurrent().Groups?.Contains(new NTAccount(group).Translate(typeof(SecurityIdentifier))) ?? true; }
        catch (Exception) { return true; }
    }

    // Traffic has a section for root\cimv2 and one for each Configuration Manager site namespace.
    static bool Cimv2(string[] allow) => allow.Contains(@"root\cimv2", StringComparer.OrdinalIgnoreCase);
    static IEnumerable<string> Sites(string[] allow) => allow.Where(n => n.StartsWith(@"root\SMS\site_", StringComparison.OrdinalIgnoreCase));

    // The caller disposes it (using) when its read has ended, and each CimClass it reads too: native MI handles
    // otherwise wait for a finalizer, and background counts make one options object for each class.
    static CimOperationOptions Opts(int sec, CancellationToken ct) => new() { Timeout = TimeSpan.FromSeconds(sec), CancellationToken = ct };

    // path is "/api/...?query" as the page sends it. Never throws: errors come back as problem+json bodies.
    public async Task<(int status, JsonNode body)> Handle(string path, CancellationToken ct)
    {
        try
        {
            var parts = path.Split('?', 2);
            var route = parts[0];
            var q = HttpUtility.ParseQueryString(parts.Length > 1 ? parts[1] : "");
            var allow = Allowed(await allowed.WaitAsync(ct));
            var traffic = Cimv2(allow) || Sites(allow).Any();
            if (route == "/api/namespaces")
            {
                var info = new JsonObject
                {
                    ["format"] = "cimcity/1", ["contract"] = 1, ["hostVersion"] = HostVersion,
                    ["capabilities"] = new JsonArray([.. new[] { "counts", "count-route", "events", "activity", "instance", "paging", "filter" }.Concat(Computer == null ? ["invoke"] : Array.Empty<string>()).Concat(traffic ? ["traffic"] : Array.Empty<string>()).Select(c => (JsonNode)c)]),
                    ["host"] = "CimCity.Desktop", ["machine"] = Computer ?? Environment.MachineName, ["timeoutSec"] = TimeoutSec, ["maxInstances"] = MaxInstances,
                    ["namespaces"] = new JsonArray([.. allow.Select(n => (JsonNode)new JsonObject { ["name"] = n })]),
                };
                if (!siteRole) info["siteRole"] = false;
                if (Unlocked) info["unlocked"] = true;
                if (Computer != null) { info["remote"] = true; info["transport"] = Transport; }
                return (200, info);
            }
            // The Services desk: locking needs nothing; unlocking needs the user's Yes in the app's own dialog (ConfirmUnlock),
            // so the page alone can't unlock it. Kept in memory only: every start of the app is locked.
            // On another machine the Services desk stays shut: its dialogs, its log and its checks are for this PC.
            if (Computer != null && route is "/api/unlock" or "/api/invoke") return Problem("locked", $"The Services desk only calls methods on this PC, not on {Computer}.");
            if (route == "/api/unlock")
            {
                var on = q["on"] == "1";
                if (on && !Unlocked && ConfirmUnlock?.Invoke() != true) return Problem("locked", "The Services desk stays locked: unlocking wasn't confirmed in the app.");
                Unlocked = on;
                return (200, new JsonObject { ["unlocked"] = on });
            }
            if (route == "/api/invoke" && !Unlocked) return Problem("locked", "The Services desk is locked. Unlock it for this session first.");
            if (route == "/api/traffic" && traffic)   // not offered: 404 not_found below, like any unknown route
            {
                // The same backstop as below: five reads for root\cimv2 and two for a site, each bounded by TimeoutSec.
                var wait = (5 + 2 * Sites(allow).Count()) * TimeoutSec + GraceSec;
                var tcts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var t = Task.Run(() => Traffic(allow, tcts.Token));
                if (await Task.WhenAny(t, Task.Delay(TimeSpan.FromSeconds(wait), ct)) == t) return await t;
                tcts.Cancel();
                return Problem("timeout", $"No answer within {wait} s; the read was cancelled.");
            }
            if (route == "/api/activity") return Activity(q, allow);
            if (route is not ("/api/classes" or "/api/instances" or "/api/instance" or "/api/count" or "/api/events" or "/api/methods" or "/api/invoke")) return Problem("not_found", $"No route for {route}.");
            // A parameter sent twice reaches q as one value with a comma between (value=a&value=b is "a,b"): refuse it.
            if (Enumerable.Range(0, q.Count).Any(i => q.GetValues(i)?.Length > 1)) return Problem("bad_param", "Send each parameter once.");
            string? nsArg = q["ns"], cls = q["class"];
            if (string.IsNullOrEmpty(nsArg)) return Problem("missing_param", "Query parameter ns is required.");
            if (route != "/api/classes" && string.IsNullOrEmpty(cls)) return Problem("missing_param", "Query parameter class is required.", nsArg);
            var name = allow.FirstOrDefault(n => n.Equals(nsArg, StringComparison.OrdinalIgnoreCase));
            if (name == null) return Problem("ns_not_allowed", "ns must be one of the namespaces listed by GET /api/namespaces.", nsArg);
            if (route == "/api/events")
            {
                // The same backstop as below. An MI cancel or a class read that hangs keeps the subscribing semaphore,
                // so without it each later events request would wait with no end.
                var ects = CancellationTokenSource.CreateLinkedTokenSource(ct);   // not disposed: an abandoned request may still hold its token
                var ev = Task.Run(() => Events(name, cls!, q["since"], q["modified"] == "1", ects.Token));
                var wait = EventLimit + TimeSpan.FromSeconds(GraceSec);
                if (await Task.WhenAny(ev, Task.Delay(wait, ct)) == ev) return await ev;
                ects.Cancel();
                return Problem("timeout", $"No answer within {wait.TotalSeconds} s; the events request was cancelled.", name, cls);
            }
            // Backstop: MI's Timeout and cancellation should end a read, but a hung provider may ignore both.
            // After the reads' combined timeouts + GraceSec the page gets 504 timeout; the stuck thread is abandoned.
            var count = route == "/api/count";
            var failKey = name + "|" + cls;
            if (count && countFail.TryGetValue(failKey, out var known)) return (known.Item1, known.Item2.DeepClone());
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);   // not disposed: an abandoned read may still hold its token
            var asking = new Stopwatch();   // runs while Invoke waits for the user's Yes/No
            // Two reads (class check, residents); one resident by key and a filtered read also read the class for its properties.
            var reads = route == "/api/instance" || !count && q["prop"] != null ? 3 : 2;
            var limit = route == "/api/classes" ? ClassSec + Landmarks.Length * TimeoutSec : route == "/api/invoke" ? TimeoutSec + InvokeSec : reads * TimeoutSec;
            var work = Task.Run(() => route switch
            {
                "/api/classes" => Classes(name, cts.Token),
                "/api/instance" => Instance(name, cls!, q, cts.Token),
                "/api/methods" => Methods(name, cls!, cts.Token),
                "/api/invoke" => Invoke(name, cls!, q, cts.Token, asking),
                _ => Instances(name, cls!, count, cts.Token, count ? null : q["skip"], count ? null : q["prop"], count ? null : q["value"]),
            });
            (int, JsonNode) r;
            // The time the user takes to answer a call's Yes/No (asking) isn't the provider's: the limit waits for it.
            var took = Stopwatch.StartNew();
            Task done;
            do
            {
                var left = TimeSpan.FromSeconds(limit + GraceSec) + asking.Elapsed - took.Elapsed;
                done = await Task.WhenAny(work, Task.Delay(left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1), ct));
            }
            while (done != work && !ct.IsCancellationRequested && (asking.IsRunning || took.Elapsed < TimeSpan.FromSeconds(limit + GraceSec) + asking.Elapsed));
            if (done == work) r = await work;
            else
            {
                cts.Cancel();
                r = Problem("timeout", $"No answer within {limit + GraceSec} s; the read was cancelled.", name, cls);
            }
            // notfound, failed, unsupported (502), timeout; not a cancel from the window closing.
            if (count && (r.Item1 is 404 or 502 or 504) && !ct.IsCancellationRequested) countFail.TryAdd(failKey, (r.Item1, r.Item2.DeepClone()));
            return r;
        }
        catch (Exception ex) { return Problem("internal", $"Unexpected {ex.GetType().FullName}."); }
    }

    (int, JsonNode) Classes(string ns, CancellationToken ct)
    {
        if (classCache.TryGetValue(ns, out var hit)) return (200, hit.DeepClone());
        var sw = Stopwatch.StartNew();
        using var opts = Opts(ClassSec, ct);
        var classes = new List<CimClass>();
        try
        {
            try
            {
                foreach (var c in session.EnumerateClasses(ns, null, opts))
                    if (c.CimSystemProperties.ClassName.StartsWith("__")) c.Dispose(); else classes.Add(c);
            }
            catch (Exception ex) { return CimProblem(ex, sw.Elapsed.TotalSeconds, ClassSec, ns, null); }
            return ClassList(ns, classes, ct);
        }
        // The answer is plain JSON and strings by now: nothing in it or in the caches refers to a class.
        finally { foreach (var c in classes) c.Dispose(); }
    }

    (int, JsonNode) ClassList(string ns, List<CimClass> classes, CancellationToken ct)
    {
        var list = new JsonArray();
        var skip = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var up = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in classes)
        {
            var o = ClassJson(c);
            skip[c.CimSystemProperties.ClassName] = SkipReason(c);
            if (c.CimSuperClassName != null) up.Add(c.CimSuperClassName);
            o["c"] = -1; o["cx"] = false; o["i"] = new JsonArray();
            // On the skip list (by name or provider): the page then never asks for its count. It already knows abstract and associations.
            if (skip[c.CimSystemProperties.ClassName] != null && !(bool)o["a"]! && !(bool)o["as"]!) o["skip"] = true;
            if (ns.Equals(@"root\cimv2", StringComparison.OrdinalIgnoreCase) && Landmarks.Contains(c.CimSystemProperties.ClassName, StringComparer.OrdinalIgnoreCase))
                try { var (n, cx, _) = Read(ns, c.CimSystemProperties.ClassName, 0, ct); o["c"] = n; o["cx"] = cx; }
                catch (Exception) { }   // a failed count stays -1
            list.Add(o);
        }
        // Cached even if a landmark count failed: provider failures here are persistent, re-scans cost seconds.
        unreadable[ns] = skip;
        parents[ns] = up;
        var body = classCache.GetOrAdd(ns, new JsonObject { ["name"] = ns, ["classes"] = list });
        return (200, body.DeepClone());
    }

    // count (GET /api/count): the same rules, key properties only, and { c, cx } without residents.
    // skipArg (paging) and prop with value (filter) are /api/instances only.
    (int, JsonNode) Instances(string ns, string cls, bool count, CancellationToken ct, string? skipArg = null, string? prop = null, string? value = null)
    {
        if (!ClassName.IsMatch(cls) || cls.Length > 256) return Problem("bad_class", "class must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns);
        if (Skip.IsMatch(cls)) return Problem("skipped", "Reading this class is slow or has side effects, so live mode never reads it.", ns, cls);
        var skip = 0;
        if (!string.IsNullOrEmpty(skipArg) && (!int.TryParse(skipArg, NumberStyles.None, CultureInfo.InvariantCulture, out skip) || skip > CountCap))
            return Problem("bad_param", $"skip must be a whole number from 0 to {CountCap}.", ns, cls);
        // prop and value come together or not at all (null: not sent).
        if ((prop != null || value != null) && (string.IsNullOrEmpty(prop) || string.IsNullOrEmpty(value)))
            return Problem("bad_param", "prop and value go together, and neither can be empty.", ns, cls);
        if (prop != null && KeyReadBlock(ns, cls, filter: true) is { } no) return Problem("skipped", no, ns, cls);
        var sw = Stopwatch.StartNew();
        try
        {
            // Associations (Win32_SubDirectory) walk the filesystem; abstract classes have no residents of their own.
            if (Unreadable(ns, cls, ct) is { } why) return Problem("skipped", why, ns, cls);
            string? where = null;
            if (prop != null)
            {
                if (!parents.ContainsKey(ns)) { var r = Classes(ns, ct); if (r.Item1 != 200) return r; }
                if (parents[ns].Contains(cls)) return Problem("skipped", "A class with subclasses is not filtered live: the query would read its subclasses too.", ns, cls);
                // A plain name only: the class's property lookup would drop a NUL and anything after it (Name%00).
                // The class lives to the end of this block: p reads its name and type from it.
                using var opts = Opts(TimeoutSec, ct);
                using var cc = ClassName.IsMatch(prop) ? session.GetClass(ns, cls, opts) : null;
                var p = cc?.CimClassProperties[prop];
                // Not Boolean: the SMS Provider answers Generic failure to "= TRUE". IDs are text or whole numbers.
                var lit = p == null || p.CimType == CimType.Boolean ? null : Wql(Typed(value!, p.CimType));
                if (lit == null) return Problem("bad_param", "prop must name a String or integer property of the class, and value must fit its type.", ns, cls);
                where = $"{p!.Name} = {lit}";   // the name as the class spells it, the value as a literal: nothing from the page is used as WQL
            }
            var (n, cx, rows) = Read(ns, cls, count ? 0 : MaxInstances, ct, keysOnly: count, skip, where);
            return (200, count ? new JsonObject { ["c"] = n, ["cx"] = cx } : new JsonObject { ["c"] = n, ["cx"] = cx, ["i"] = rows });
        }
        catch (Exception ex)
        {
            if (prop != null) KeyCrash(Hr(ex), ns, cls);
            return CimProblem(ex, sw.Elapsed.TotalSeconds, TimeoutSec, ns, cls);
        }
    }

    // One resident with every property (GET /api/instance): GetInstance by the key values in key.<name>=<value>.
    // A list from the SMS Provider leaves lazy properties empty (a collection's rules, an application's SDMPackageXML).
    (int, JsonNode) Instance(string ns, string cls, System.Collections.Specialized.NameValueCollection q, CancellationToken ct)
    {
        if (!ClassName.IsMatch(cls) || cls.Length > 256) return Problem("bad_class", "class must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns);
        if (Skip.IsMatch(cls)) return Problem("skipped", "Reading this class is slow or has side effects, so live mode never reads it.", ns, cls);
        if (KeyReadBlock(ns, cls, filter: false) is { } no) return Problem("skipped", no, ns, cls);
        var sw = Stopwatch.StartNew();
        try
        {
            if (Unreadable(ns, cls, ct) is { } why) return Problem("skipped", why, ns, cls);
            // The class lives to the end of this try: the keys read their names and types from it.
            using var opts = Opts(TimeoutSec, ct);
            using var cc = session.GetClass(ns, cls, opts);
            var keys = cc.CimClassProperties.Where(p => p.Qualifiers["Key"] != null).ToList();
            if (keys.Count == 0) return Problem("bad_param", "This class has no key properties, so a resident can't be asked for by key.", ns, cls);
            using var k = new CimInstance(cls, ns);
            foreach (var p in keys)
            {
                var v = q["key." + p.Name] is string text ? (p.CimType == CimType.DateTime ? Stamp(text) : Typed(text, p.CimType)) : null;
                if (v == null) return Problem("bad_param", $"Send every key property (String, integer or Boolean) as {string.Join(", ", keys.Select(x => "key." + x.Name))}.", ns, cls);
                k.CimInstanceProperties.Add(CimProperty.Create(p.Name, v, p.CimType, CimFlags.Key));
            }
            using var getOpts = Opts(TimeoutSec, ct);
            using var inst = session.GetInstance(ns, k, getOpts);
            // The provider can answer with another resident than the one asked for (SMS_StatInsStr matched on RecordID only): never merge it.
            // A DateTime key is not compared: the provider may round it.
            if (keys.Any(p => p.CimType != CimType.DateTime && !string.Equals(Convert.ToString(inst.CimInstanceProperties[p.Name]?.Value, CultureInfo.InvariantCulture), Convert.ToString(k.CimInstanceProperties[p.Name].Value, CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)))
                return Problem("notfound", "The provider answered with a different resident than the one asked for.", ns, cls);
            return (200, new JsonObject { ["i"] = Row(inst, full: true) });
        }
        catch (Exception ex)
        {
            KeyCrash(Hr(ex), ns, cls);
            return CimProblem(ex, sw.Elapsed.TotalSeconds, TimeoutSec, ns, cls);
        }
    }

    // Every method of a class with its parameters, from the class definition (GET /api/methods). Read-only.
    (int, JsonNode) Methods(string ns, string cls, CancellationToken ct)
    {
        if (!ClassName.IsMatch(cls) || cls.Length > 256) return Problem("bad_class", "class must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns);
        var sw = Stopwatch.StartNew();
        try
        {
            using var opts = Opts(TimeoutSec, ct);
            using var cc = session.GetClass(ns, cls, opts);
            static JsonArray Of(CimMethodDeclaration m, string dir) => new([.. m.Parameters.Where(p => p.Qualifiers[dir] != null && p.Name != "ReturnValue")
                .Select(p => (JsonNode)new JsonObject { ["n"] = p.Name, ["t"] = p.CimType.ToString() })]);
            // call: false for a method the desk doesn't call from its list (CmRefusal with no parameters: off the ConfigMgr list,
            // or a client notification, which is sent from a device).
            var none = new NameValueCollection();
            return (200, new JsonObject { ["m"] = new JsonArray([.. cc.CimClassMethods.Select(m => { var o = new JsonObject
            {
                ["n"] = m.Name, ["static"] = m.Qualifiers["Static"] != null, ["r"] = m.ReturnType.ToString(), ["in"] = Of(m, "In"), ["out"] = Of(m, "Out"),
            }; if (CmRefusal(ns, cls, m.Name, none) != null) o["call"] = false; return (JsonNode)o; })]) });
        }
        catch (Exception ex) { return CimProblem(ex, sw.Elapsed.TotalSeconds, TimeoutSec, ns, cls); }
    }

    // One method call (POST /api/invoke), only while Unlocked (Handle checks that first). The instance is named by its key
    // properties (key.<name>, built as Instance builds them, never a query); parameters are in.<name>, only those the method
    // declares In, typed as declared (String, integer, Boolean). Anything else in the query is refused. A static method takes no keys.
    // Then the user is asked (ConfirmCall, the app's own Yes/No) every time; a No, or no one to ask, is declined and logged.
    (int, JsonNode) Invoke(string ns, string cls, NameValueCollection q, CancellationToken ct, Stopwatch asking)
    {
        var method = q["method"];
        if (!ClassName.IsMatch(cls) || cls.Length > 256) return Problem("bad_class", "class must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns);
        if (string.IsNullOrEmpty(method)) return Problem("missing_param", "Query parameter method is required.", ns, cls);
        if (!ClassName.IsMatch(method) || method.Length > 256) return Problem("bad_class", "method must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns, cls);
        if (CmRefusal(ns, cls, method, q) is { } cm) return Problem("bad_param", cm, ns, cls);
        const string sideEffects = "Reading this class has side effects, so the Services desk doesn't call it.";
        if (Skip.IsMatch(cls)) return Problem("skipped", sideEffects, ns, cls);
        if (KeyReadBlock(ns, cls, filter: false) is { } no) return Problem("skipped", no, ns, cls);
        var sw = Stopwatch.StartNew();
        JsonObject? line = null;
        try
        {
            using var opts = Opts(TimeoutSec, ct);
            using var cc = session.GetClass(ns, cls, opts);
            if (SkipProvider.IsMatch(cc.CimClassQualifiers["provider"]?.Value as string ?? "")) return Problem("skipped", sideEffects, ns, cls);
            var m = cc.CimClassMethods.FirstOrDefault(x => x.Name.Equals(method, StringComparison.OrdinalIgnoreCase));
            if (m == null) return Problem("bad_param", $"{cls} has no method {method}.", ns, cls);
            var isStatic = m.Qualifiers["Static"] != null;
            var keys = isStatic ? [] : cc.CimClassProperties.Where(p => p.Qualifiers["Key"] != null).ToList();
            if (!isStatic && keys.Count == 0) return Problem("bad_param", "This class has no key properties, so a resident can't be named.", ns, cls);
            var ins = m.Parameters.Where(p => p.Qualifiers["In"] != null).ToList();
            foreach (var a in q.AllKeys)
                if (!(a is "ns" or "class" or "method"
                      || a != null && a.StartsWith("key.", StringComparison.Ordinal) && keys.Any(p => p.Name.Equals(a[4..], StringComparison.OrdinalIgnoreCase))
                      || a != null && a.StartsWith("in.", StringComparison.Ordinal) && ins.Any(p => p.Name.Equals(a[3..], StringComparison.OrdinalIgnoreCase))))
                    return Problem("bad_param", $"{a} is neither a key.<name> of {cls} nor an in.<name> that {m.Name} declares In.", ns, cls);
            using var target = isStatic ? null : new CimInstance(cls, ns);
            var keyLog = new JsonObject();
            List<string> filter = [], psArgs = [];
            foreach (var p in keys)
            {
                var v = q["key." + p.Name] is string text ? (p.CimType == CimType.DateTime ? Stamp(text) : Typed(text, p.CimType)) : null;
                if (v == null) return Problem("bad_param", $"Send every key property (String, integer or Boolean) as {string.Join(", ", keys.Select(x => "key." + x.Name))}.", ns, cls);
                target!.CimInstanceProperties.Add(CimProperty.Create(p.Name, v, p.CimType, CimFlags.Key));
                keyLog[p.Name] = q["key." + p.Name];
                filter.Add($"{p.Name} = {(v is string or DateTime ? Wql(q["key." + p.Name]) : v is bool b ? (b ? "TRUE" : "FALSE") : Wql(v))}");
            }
            using var args = new CimMethodParametersCollection();
            var argLog = new JsonObject();
            foreach (var p in ins)
            {
                if (q["in." + p.Name] is not string text) continue;   // not sent: the method's own default
                // A UInt32Array takes one value (a client notification's TargetResourceIDs: one device).
                var v = p.CimType == CimType.UInt32Array ? (Typed(text, CimType.UInt32) is uint u ? new[] { u } : null) : Typed(text, p.CimType);
                if (v == null) return Problem("bad_param", $"in.{p.Name} must be a {p.CimType}; only String, integer and Boolean parameters, and one UInt32 for a UInt32Array, can be sent.", ns, cls);
                args.Add(CimMethodParameter.Create(p.Name, v, p.CimType, CimFlags.In));
                argLog[p.Name] = Secret(p.Name) ? "(hidden)" : text;
                psArgs.Add($"{p.Name} = {(Secret(p.Name) ? "'(hidden)'" : v is string s ? "'" + s.Replace("'", "''") + "'" : v is bool b ? (b ? "$true" : "$false") : text)}");
            }
            // No call that can't be logged: the log must open before anything runs.
            try { lock (logLock) { Directory.CreateDirectory(Path.GetDirectoryName(InvokeLog)!); File.AppendAllText(InvokeLog, ""); } }
            catch (Exception ex) { return Problem("internal", $"Couldn't open the invoke log ({ex.GetType().Name}), so nothing was called.", ns, cls); }
            var cn = cc.CimSystemProperties.ClassName;
            line = new JsonObject { ["time"] = DateTime.UtcNow.ToString("o"), ["ns"] = ns, ["class"] = cn, ["method"] = m.Name, ["key"] = keyLog, ["in"] = argLog };
            // Asked every time, after every check, in the app's own dialog: nothing in the page can answer it.
            var psNs = ns.Replace('\\', '/');
            var ps = (isStatic ? $"Invoke-CimMethod -Namespace {psNs} -ClassName {cn}"
                               : $"Get-CimInstance -Namespace {psNs} -ClassName {cn} -Filter \"{Regex.Replace(string.Join(" AND ", filter), "[`$\"]", "`$0")}\" | Invoke-CimMethod")
                     + $" -MethodName {m.Name}" + (psArgs.Count > 0 ? $" -Arguments @{{ {string.Join("; ", psArgs)} }}" : "");
            var ask = $"Call this CIM method now?\n\nNamespace: {ns}\nClass: {cn}\nMethod: {m.Name}\n" +
                      $"Instance: {(isStatic ? "none (a static method)" : string.Join(", ", keyLog.Select(k => $"{k.Key} = {k.Value}")))}\n" +
                      $"Parameters: {(argLog.Count == 0 ? "none" : string.Join(", ", argLog.Select(k => $"{k.Key} = {k.Value}{CmNote(cn, m.Name, k.Key, (string?)k.Value)}")))}\n\n" +
                      $"The same in PowerShell:\n{ps}\n\nIt can change this machine, and it may not be undone. It is written to {InvokeLog}.";
            bool yes;
            asking.Start();
            try { yes = ConfirmCall?.Invoke(ask) == true; } finally { asking.Stop(); }
            if (!yes || ct.IsCancellationRequested)
            {
                line["declined"] = true;
                Log(line);
                return Problem("declined", "You said No in CimCity's dialog, so the method wasn't called.", ns, cls);
            }
            using var callOpts = Opts(InvokeSec, ct);
            using var r = isStatic ? session.InvokeMethod(ns, cls, m.Name, args, callOpts) : session.InvokeMethod(ns, target!, m.Name, args, callOpts);
            var outs = new JsonObject();
            foreach (var p in r.OutParameters)
                if (Plain(p.Value, true) is { } v) outs[p.Name] = JsonSerializer.SerializeToNode(v, Json);
            var body = new JsonObject { ["ReturnValue"] = JsonSerializer.SerializeToNode(Plain(r.ReturnValue?.Value, true), Json), ["out"] = outs };
            line["ReturnValue"] = body["ReturnValue"]?.DeepClone();
            var outLog = new JsonObject();
            foreach (var (k, v) in outs) outLog[k] = Secret(k) ? "(hidden)" : v?.DeepClone();
            line["out"] = outLog;
            Log(line);
            return (200, body);
        }
        catch (Exception ex)
        {
            var (status, err) = CimProblem(ex, sw.Elapsed.TotalSeconds, InvokeSec, ns, cls);
            if (line != null) { line["error"] = new JsonObject { ["code"] = err["code"]?.DeepClone(), ["detail"] = err["detail"]?.DeepClone() }; Log(line); }
            return (status, err);
        }
    }

    // A parameter that may carry a credential is never written to the log, by its name.
    // ponytail: a name pattern; add a name here if a class's secret parameter is called something else.
    internal static bool Secret(string name) => Regex.IsMatch(name, "pass|pwd|secret|credential|token", RegexOptions.IgnoreCase);

    // ConfigMgr (root\SMS..., root\ccm...): the Services desk calls only these methods there, checked by name before anything is
    // read. A client notification goes to exactly one device, and only as one of CmTypes (ClientActionType: 8 machine policy,
    // 9 user policy, 10 discovery data, 11 software inventory, 12 hardware inventory). Why it's refused, or null when it isn't.
    static readonly string[] CmCalls = ["SMS_Collection.RequestRefresh", "SMS_ClientOperation.InitiateClientOperation", "CCM_ClientUtilities.DetermineIfRebootPending", "CCM_ClientUtilities.GetMachinePolicy"];
    static readonly Dictionary<uint, string> CmTypes = new() { [8] = "machine policy retrieval", [9] = "user policy retrieval", [10] = "discovery data collection", [11] = "software inventory", [12] = "hardware inventory" };
    // A client notification's parameters in the app's dialog, readable: "Type = 8 (machine policy retrieval)".
    internal static string CmNote(string cls, string method, string param, string? value) =>
        !cls.Equals("SMS_ClientOperation", StringComparison.OrdinalIgnoreCase) || !method.Equals("InitiateClientOperation", StringComparison.OrdinalIgnoreCase) ? ""
        : param.Equals("Type", StringComparison.OrdinalIgnoreCase) && uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var t) && CmTypes.TryGetValue(t, out var n) ? $" ({n})"
        : param.Equals("TargetResourceIDs", StringComparison.OrdinalIgnoreCase) ? " (the one device's ResourceID)"
        : param.Equals("TargetCollectionID", StringComparison.OrdinalIgnoreCase) ? " (the collection it is sent through)" : "";
    internal static string? CmRefusal(string ns, string cls, string method, NameValueCollection q)
    {
        if (!Regex.IsMatch(ns, @"^root\\(sms|ccm)(\\|$)", RegexOptions.IgnoreCase)) return null;
        if (!CmCalls.Contains(cls + "." + method, StringComparer.OrdinalIgnoreCase)) return $"In ConfigMgr the Services desk calls only {string.Join(", ", CmCalls)}.";
        if (!cls.Equals("SMS_ClientOperation", StringComparison.OrdinalIgnoreCase)) return null;
        return uint.TryParse(q["in.Type"], NumberStyles.None, CultureInfo.InvariantCulture, out var t) && CmTypes.ContainsKey(t)
            && uint.TryParse(q["in.TargetResourceIDs"], NumberStyles.None, CultureInfo.InvariantCulture, out _) && !string.IsNullOrEmpty(q["in.TargetCollectionID"]) ? null
            : $"A client notification goes to one device: in.Type one of {string.Join(", ", CmTypes.Keys)}, in.TargetResourceIDs one ResourceID, and in.TargetCollectionID.";
    }

    void Log(JsonObject line)
    {
        try
        {
            lock (logLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(InvokeLog)!);
                File.AppendAllText(InvokeLog, line.ToJsonString() + Environment.NewLine);
            }
        }
        catch (Exception ex) { Console.Error.WriteLine($"CimCity: couldn't write {InvokeLog}: {ex.Message}"); }
    }

    // Get-CimCityKeyReadBlock: why cls is never read by key or (filter) filtered, or null when it can be.
    string? KeyReadBlock(string ns, string cls, bool filter) =>
        SkipByKey.Contains(cls) ? (filter ? "This class is never filtered live: a read by key crashes the SMS Provider, and a filtered read is not known to be safe."
                                          : "This class is never read one resident at a time: that read crashes the SMS Provider.")
        : keyCrash.ContainsKey(ns + "|" + cls) ? "A read of this class by key or with a filter answered 0x00040004 (timed out) in this session, which is what an SMS Provider crash looks like, so it isn't read that way again until the app restarts. Its list and count still work."
        : null;

    // Register-CimCityKeyCrash: a read by key or a filtered read that answered 0x00040004 (WBEM_S_TIMEDOUT) blocks that class for
    // such reads for the session, with one line on stderr. The known SMS Provider crash looked exactly like this. A list or
    // count that times out doesn't count: big site classes do that on a 2 s background count.
    internal void KeyCrash(uint hr, string ns, string cls)
    {
        if (hr == 0x00040004 && keyCrash.TryAdd(ns + "|" + cls, true))
            Console.Error.WriteLine($"CimCity: {cls} in {ns} answered 0x00040004 to a read by key or filter; not read that way again this session.");
    }

    // A value the page sent as text, as the type of the class property it is for: null when the property isn't a
    // String, integer or Boolean, or the text doesn't fit (a control character, a line break or NUL, fits nothing: WQL can't
    // carry one, and a key is never one). Wql: that value as a literal, strings quoted with \ and ' escaped.
    static object? Typed(string text, CimType t)
    {
        const NumberStyles n = NumberStyles.AllowLeadingSign;
        var c = CultureInfo.InvariantCulture;
        if (text.Length > 1000 || t != CimType.String && !Scalar.IsMatch(text)) return null;
        try
        {
            return t switch
            {
                CimType.String => text.Any(char.IsControl) ? null : text,
                CimType.Boolean => bool.Parse(text),
                CimType.SInt8 => sbyte.Parse(text, n, c), CimType.UInt8 => byte.Parse(text, n, c),
                CimType.SInt16 => short.Parse(text, n, c), CimType.UInt16 => ushort.Parse(text, n, c),
                CimType.SInt32 => int.Parse(text, n, c), CimType.UInt32 => uint.Parse(text, n, c),
                CimType.SInt64 => long.Parse(text, n, c), CimType.UInt64 => ulong.Parse(text, n, c),
                _ => (object?)null,
            };
        }
        catch (Exception) { return null; }
    }

    // A DateTime key as the page sends it (the ISO text of the list's value). Keys only: no filter by date.
    static object? Stamp(string text) =>
        text.Length <= 64 && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : null;

    static string? Wql(object? v) => v switch
    {
        null => null,
        string s => "'" + s.Replace(@"\", @"\\").Replace("'", @"\'") + "'",
        _ => Convert.ToString(v, CultureInfo.InvariantCulture),
    };

    // Why cls is never read live, or null when it can be. From the class list when it was served, else one class read
    // (throws on CIM errors).
    string? Unreadable(string ns, string cls, CancellationToken ct)
    {
        if (unreadable.TryGetValue(ns, out var m) && m.TryGetValue(cls, out var known)) return known;
        using var opts = Opts(TimeoutSec, ct);
        using var cc = session.GetClass(ns, cls, opts);
        return SkipReason(cc);
    }

    // Get-CimCitySkipReason in CimShared.ps1: on the skip list by name or by provider, abstract, or an association.
    static string? SkipReason(CimClass c)
    {
        var q = c.CimClassQualifiers;
        if (Skip.IsMatch(c.CimSystemProperties.ClassName) || SkipProvider.IsMatch(q["provider"]?.Value as string ?? ""))
            return "Reading this class is slow or has side effects, so live mode never reads it.";
        return Abstract(c) || q["Association"] != null ? "Abstract and association classes are not read live." : null;
    }

    // Abstract is a restricted qualifier: only the class that declares it is abstract. Over WinRM a subclass of a system
    // event class (__ExtrinsicEvent) gets its parent's Abstract too, marked ToSubclass, which no class declares locally:
    // Win32_ProcessStartTrace would be a blueprint there and an event class here. So a ToSubclass Abstract is the parent's.
    static bool Abstract(CimClass c) => c.CimClassQualifiers["Abstract"] is { } a && (a.Flags & CimFlags.ToSubclass) == 0;

    // Events: one MI subscription, for the building the page has open: one __InstanceOperationEvent WITHIN 2 poll
    // whatever the page asks (three polls held three snapshots of the class against WMI's per-user polling quota). Same
    // rules: created/deleted residents numbered by seq, since = the last number seen,
    // lost when since is from before this subscription or fell off the 500-event cap, dropped after 30 s without a request.
    // Modified residents only when the page asks (modified=1), never for a KeyReadBlock class; otherwise dropped here.
    // One queued row per resident, the latest; more than ModBurst changes less than 1 s apart turns them off and answers
    // lost once. They come back after ModQuiet without another burst, or when a client starts over (no since).
    const int ModBurst = 100;
    // How often WMI polls the open building's class.
    const int EventWithinSec = 2;
    internal TimeSpan ModQuiet = TimeSpan.FromSeconds(60);   // shorter in the self-test
    readonly object evLock = new();
    readonly List<(long n, string t, JsonObject i, string? k)> queue = [];
    readonly SemaphoreSlim arrived = new(0);
    readonly System.Threading.Timer idle;
    IDisposable? sub;
    // One request at a time makes or moves the subscription: two asks that interleave must not both subscribe, or the
    // first is overwritten and never disposed (it would poll WMI until the app exits).
    internal readonly SemaphoreSlim subscribing = new(1, 1);   // internal: the self-test holds it to check the backstop
    // The host's own limit for one events request, before GraceSec: a class read and two tries to subscribe (TimeoutSec
    // each, 500 ms between), the 1 s wait for events, and the 2 s read in EventFailed.
    internal TimeSpan EventLimit = TimeSpan.FromSeconds(3 * TimeoutSec + 4);   // shorter in the self-test
    // "ns|class" -> the problem its subscription got, answered again for EventFailSec
    // without subscribing, so no client can spin the provider (a WITHIN poll that fails with Quota violation).
    const int EventFailSec = 30;
    readonly ConcurrentDictionary<string, (DateTime until, int status, JsonNode body)> eventFail = new(StringComparer.OrdinalIgnoreCase);
    // Subscriptions made and not yet disposed: at most one. The self-test checks it.
    int open;
    internal int OpenSubscriptions => Volatile.Read(ref open);
    internal bool EventFailCached(string ns, string cls) => eventFail.ContainsKey(ns + "|" + cls);
    string? watchKey;
    Exception? watchError;
    long seq, watchBase;
    DateTime watchLast, modAt;
    bool want;           // modifications asked for (and allowed)
    DateTime? capped;    // modifications off since a burst: when the last one was
    int modBurst;

    async Task<(int, JsonNode)> Events(string ns, string cls, string? since, bool mods, CancellationToken ct)
    {
        if (!ClassName.IsMatch(cls) || cls.Length > 256) return Problem("bad_class", "class must match ^[A-Za-z_][A-Za-z0-9_]*$ and be at most 256 characters.", ns);
        if (Skip.IsMatch(cls)) return Problem("skipped", "Reading this class is slow or has side effects, so live mode never reads it.", ns, cls);
        var failKey = ns + "|" + cls;
        if (eventFail.TryGetValue(failKey, out var failed) && DateTime.UtcNow < failed.until) return (failed.status, failed.body.DeepClone());
        var asked = mods;
        mods &= KeyReadBlock(ns, cls, filter: false) == null;   // not for a class that isn't read by key (SkipByKey or KeyCrash)
        var key = ns + "|" + cls;
        bool fresh;
        lock (evLock) fresh = watchKey != key;
        if (fresh)
        {
            await subscribing.WaitAsync(ct);
            try
            {
                lock (evLock) fresh = watchKey != key;   // another ask may have made it meanwhile
                if (fresh)
                {
                    StopWatch();
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        if (Unreadable(ns, cls, ct) is { } why) return Problem("skipped", why, ns, cls);
                    }
                    catch (Exception ex) { return EventFailed(ex, sw.Elapsed.TotalSeconds, ns, cls, ct); }
                    lock (evLock) { watchKey = key; watchBase = ++seq; watchLast = DateTime.UtcNow; want = mods; capped = null; modBurst = 0; }
                    ActDrop(key);   // the open building's own subscription is the only poll of this class
                    var err = await Subscribe(ns, cls, key, ct);
                    if (err != null && ErrorCode(err, sw.Elapsed.TotalSeconds, TimeoutSec) == "failed")
                    {
                        // Refused with failed (Call cancelled, Quota violation): often the subscription of a process that has just
                        // closed or been killed, still counted against this user until WMI lets it go. Once more after 500 ms.
                        await Task.Delay(500, ct);
                        err = await Subscribe(ns, cls, key, ct);
                    }
                    if (err != null) { StopWatch(key); return EventFailed(err, sw.Elapsed.TotalSeconds, ns, cls, ct); }
                }
            }
            finally { subscribing.Release(); }
        }
        bool empty;
        lock (evLock) empty = queue.Count == 0 && watchError == null;
        if (empty) await arrived.WaitAsync(1000, ct);   // at most 1 s
        Exception? dead;
        lock (evLock)
        {
            dead = watchKey == key ? watchError : null;
            if (dead == null)
            {
                watchLast = DateTime.UtcNow;
                if (watchKey == key)
                {
                    if (want != mods) SetModified(mods, null);
                    // Off after a burst: back after ModQuiet without another, or at once for a client starting over (no since).
                    else if (capped is { } at && (since == null || DateTime.UtcNow - at >= ModQuiet)) SetModified(true, null);
                }
                var s = seq;
                var lost = false;
                if (long.TryParse(since, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                {
                    s = n;
                    lost = n < watchBase || n > seq || watchKey != key;
                    // One page per app: what it has seen can go. A second client asking since before that is answered lost.
                    foreach (var x in queue) if (x.n <= n) watchBase = Math.Max(watchBase, x.n);
                    queue.RemoveAll(x => x.n <= n);
                }
                var evs = new JsonArray([.. queue.Where(x => x.n > s).Select(x => (JsonNode)new JsonObject { ["t"] = x.t, ["i"] = x.i.DeepClone() })]);
                var body = new JsonObject { ["cursor"] = seq, ["lost"] = lost, ["events"] = evs };
                if (asked) body["modified"] = watchKey != key || (want && capped == null);   // false: modifications are off for this building
                return (200, body);
            }
        }
        StopWatch(key);
        return EventFailed(dead!, 0, ns, cls, ct);
    }

    // Subscribes the way Register-CimIndicationEvent does (docs/live-contract.md, events): ReportOperationStarted, then wait
    // until WMI has started the subscription (OnNext with no result) or refused it (OnError), at most TimeoutSec. Before,
    // a refusal came back one or more requests later, as a subscription that died. Null: started, or still starting (a
    // later error arrives through watchError, as before).
    async Task<Exception?> Subscribe(string ns, string cls, string key, CancellationToken ct)
    {
        var started = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var opts = new CimOperationOptions { Flags = CimOperationFlags.ReportOperationStarted };
        // cls matched ClassName, so it is safe inside the WQL string.
        var made = Counted(eventSession.SubscribeAsync(ns, "WQL", $"SELECT * FROM __InstanceOperationEvent WITHIN {EventWithinSec} WHERE TargetInstance ISA '{cls}'", opts)
            .Subscribe(new Observer(r => { if (r == null) started.TrySetResult(null); else Arrive(key, r); },
                                    ex => { if (!started.TrySetResult(ex)) { lock (evLock) if (watchKey == key) watchError ??= ex; arrived.Release(); } })), opts);
        try { await started.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSec), ct); } catch (Exception) { }
        started.TrySetResult(null);   // not started yet: go on as before; a later refusal can't win this any more, so it reaches watchError
        var err = started.Task.Result;
        // Refused, or stopped meanwhile (the window closing, the idle timer): it goes, rather than outlive the watch.
        bool mine;
        lock (evLock) { mine = err == null && watchKey == key && sub == null; if (mine) sub = made; }
        if (!mine) made.Dispose();
        return err;
    }

    // The problem a subscription got, remembered for EventFailSec. WMI refuses a
    // subscription to a class this account can't read with Access denied or with Call cancelled, by turns. One resident,
    // keys only, says which: a class that can't be read is denied every time.
    (int, JsonNode) EventFailed(Exception err, double elapsed, string ns, string cls, CancellationToken ct)
    {
        if (ErrorCode(err, elapsed, TimeoutSec) == "failed")
            try
            {
                using var opts = Opts(2, ct);
                opts.KeysOnly = true; opts.Flags = CimOperationFlags.PolymorphismShallow;
                using var one = session.EnumerateInstances(ns, cls, opts).FirstOrDefault();
            }
            catch (Exception ex) when (ErrorCode(ex, 0, 2) == "denied") { err = ex; elapsed = 0; }
            catch (Exception) { }
        var p = CimProblem(err, elapsed, TimeoutSec, ns, cls);
        // Not a cancel (the backstop, the window closing): that says nothing about the class, as for a count in Handle.
        if (!ct.IsCancellationRequested) eventFail[ns + "|" + cls] = (DateTime.UtcNow.AddSeconds(EventFailSec), p.Item1, p.Item2.DeepClone());
        return p;
    }

    // Counts a subscription until it is disposed, once; its options go with it.
    IDisposable Counted(IDisposable d, IDisposable opts)
    {
        Interlocked.Increment(ref open);
        var done = 0;
        return new Disposer(() => { if (Interlocked.Exchange(ref done, 1) == 0) { Interlocked.Decrement(ref open); d.Dispose(); opts.Dispose(); } });
    }
    sealed class Disposer(Action a) : IDisposable { public void Dispose() => a(); }

    // The app is closing (or the self-test ends): cancel the subscription now, rather than leave WMI to notice the
    // process has gone.
    internal void StopEvents() { StopWatch(); ActStop(); }

    // The self-test's end: the subscription, then the session (CimSession.Dispose closes it and waits for its operations).
    internal void Close()
    {
        StopWatch(); ActStop();
        idle.Dispose();
        eventSession.Dispose();
        actSession.Dispose();
        session.Dispose();
    }

    static readonly Dictionary<string, string> EventKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["__InstanceCreationEvent"] = "created", ["__InstanceDeletionEvent"] = "deleted", ["__InstanceModificationEvent"] = "modified",
    };

    void Arrive(string key, CimSubscriptionResult r)
    {
        using var ev = r.Instance;
        if (ev == null || !EventKinds.TryGetValue(ev.CimSystemProperties.ClassName, out var t)) return;
        if (t == "modified")
            lock (evLock)
            {
                if (watchKey != key || !want) return;
                // Counted while off too: another burst keeps them off.
                var now = DateTime.UtcNow;
                modBurst = now - modAt < TimeSpan.FromSeconds(1) ? modBurst + 1 : 1;
                modAt = now;
                if (modBurst > ModBurst) { if (capped == null) { SetModified(true, null); arrived.Release(); } capped = now; }
                if (capped != null) return;
            }
        var ti = ev.CimInstanceProperties["TargetInstance"]?.Value as CimInstance;
        var row = ti != null ? Row(ti) : new JsonObject();
        string? k = null;
        // One queued row per resident (its key values): a newer change replaces one the page hasn't confirmed.
        if (t == "modified")
        {
            k = string.Join("\n", ti?.CimInstanceProperties.Where(p => (p.Flags & CimFlags.Key) != 0).Select(p => $"{p.Name}={Plain(p.Value)}") ?? []);
            if (k == "") k = row.ToJsonString();
        }
        lock (evLock)
        {
            if (watchKey != key || t == "modified" && (!want || capped != null)) return;
            if (k != null) queue.RemoveAll(x => x.k == k);
            queue.Add((++seq, t, row, k));
            while (queue.Count > 500) { watchBase = queue[0].n; queue.RemoveAt(0); }
        }
        arrived.Release();
    }

    // Under evLock: modifications asked for or not, and off since a burst. Queued
    // changes go and the page's since falls behind (lost), so it re-reads: it has missed changes, or must forget them.
    void SetModified(bool on, DateTime? off)
    {
        want = on; capped = off;
        queue.RemoveAll(x => x.t == "modified");
        watchBase = ++seq;
    }

    // Disposes outside the lock: cancelling an MI operation can wait for a callback that wants it.
    // With key: only if the watch is still that one (another ask may have moved it).
    void StopWatch(string? key = null)
    {
        IDisposable? old;
        lock (evLock)
        {
            if (key != null && watchKey != key) return;
            old = sub; sub = null; watchKey = null; watchError = null; queue.Clear();
        }
        try { old?.Dispose(); } catch (Exception) { }
    }

    sealed class Observer(Action<CimSubscriptionResult> next, Action<Exception> error) : IObserver<CimSubscriptionResult>
    {
        public void OnNext(CimSubscriptionResult value) => next(value);
        public void OnError(Exception e) => error(e);
        public void OnCompleted() { }
    }

    // Activity: how much changes in buildings the page is not looking at. The page names up to ActBudget classes
    // (the ones in view, busiest first); each gets one __InstanceOperationEvent WITHIN ActWithinSec subscription on its own
    // session, and the answer is a count of creations, deletions and modifications since the last answer, never a row.
    // Counting touches no property of the event, so a class that changes all the time costs one integer a change.
    // Least recently asked classes go when the budget is full. The class the open building watches (/api/events) is never
    // subscribed here as well: two polls of one class are what failed with Quota violation. Skipped and unreadable
    // classes are refused by code in `refused`. Everything stops after ActIdleSec without a request.
    // Namespaces named in schema= get one __ClassOperationEvent WITHIN ActSchemaSec subscription: classes created or
    // deleted, which the class list and skip cache then forget so /api/classes shows the change.
    const int ActBudget = 6, ActSchemaBudget = 2, ActWithinSec = 5, ActSchemaSec = 10, ActIdleSec = 30, ActEvents = 100;
    readonly CimSession actSession;
    readonly object actLock = new();
    readonly Dictionary<string, Act> acts = new(StringComparer.OrdinalIgnoreCase);
    readonly List<JsonObject> actSchema = [], actSpaces = [];
    readonly ConcurrentQueue<(string name, bool created)> spaceQ = new();
    readonly SemaphoreSlim actStarting = new(1, 1);   // subscriptions start one at a time: started together they failed
    DateTime actLast, actSince = DateTime.UtcNow;
    internal int ActOpen { get { lock (actLock) return acts.Values.Count(a => a.Sub != null); } }
    sealed class Act : IDisposable { public void Dispose() { try { Sub?.Dispose(); } catch (Exception) { } } public IDisposable? Sub; public int C, D, M; public DateTime Last; public string? Refused; public bool Starting; public bool Schema; public bool Spaces; }

    (int, JsonNode) Activity(NameValueCollection q, string[] allow)
    {
        if (Enumerable.Range(0, q.Count).Any(i => q.GetValues(i)?.Length > 1)) return Problem("bad_param", "Send each parameter once.");
        var want = new List<(string ns, string cls)>();
        var refused = new JsonObject();
        foreach (var e in (q["watch"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var a = e.Split('|');
            if (a.Length != 2 || !ClassName.IsMatch(a[1]) || a[1].Length > 256) return Problem("bad_param", "watch is ns|class,ns|class with valid class names.");
            var ns = allow.FirstOrDefault(n => n.Equals(a[0], StringComparison.OrdinalIgnoreCase));
            if (ns == null) return Problem("ns_not_allowed", "Every ns in watch must be one of the namespaces listed by GET /api/namespaces.", a[0]);
            if (!want.Contains((ns, a[1]))) want.Add((ns, a[1]));
        }
        var schema = new List<string>();
        foreach (var e in (q["schema"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var ns = allow.FirstOrDefault(n => n.Equals(e, StringComparison.OrdinalIgnoreCase));
            if (ns == null) return Problem("ns_not_allowed", "Every ns in schema must be one of the namespaces listed by GET /api/namespaces.", e);
            if (!schema.Contains(ns, StringComparer.OrdinalIgnoreCase)) schema.Add(ns);
        }
        if (want.Count > ActBudget || schema.Count > ActSchemaBudget) return Problem("bad_param", $"At most {ActBudget} classes in watch and {ActSchemaBudget} namespaces in schema.");
        while (spaceQ.TryDequeue(out var sp))   // namespace events the subscription queued: judged here, not in its callback
        {
            var path = Space(sp.name, sp.created);
            if (path != null) lock (actLock) { actSpaces.Add(new JsonObject { ["ns"] = path, ["t"] = sp.created ? "created" : "deleted" }); if (actSpaces.Count > ActEvents) actSpaces.RemoveAt(0); }
        }
        string? openKey; lock (evLock) openKey = watchKey;
        var now = DateTime.UtcNow;
        var start = new List<string>();
        var evicted = new List<Act>();
        lock (actLock)
        {
            actLast = now;
            foreach (var (ns, cls) in want)
            {
                var k = ns + "|" + cls;
                if (k.Equals(openKey, StringComparison.OrdinalIgnoreCase)) { refused[k] = "open"; if (acts.Remove(k, out var mine)) evicted.Add(mine); continue; }   // never two polls of one class
                if (Skip.IsMatch(cls)) { refused[k] = "skipped"; continue; }
                if (eventFail.TryGetValue(k, out var f) && now < f.until) { refused[k] = (string?)f.body["code"] ?? "failed"; continue; }
                if (!acts.TryGetValue(k, out var a)) { acts[k] = a = new Act(); start.Add(k); }
                a.Last = now;
                if (a.Refused != null) refused[k] = a.Refused;
            }
            if (q["spaces"] == "1")
            {
                if (!acts.TryGetValue("spaces|root", out var sp)) { acts["spaces|root"] = sp = new Act { Spaces = true }; start.Add("spaces|root"); }
                sp.Last = now;
                if (sp.Refused != null) refused["spaces"] = sp.Refused;
            }
            foreach (var ns in schema)
            {
                var k = "schema|" + ns;
                if (!acts.TryGetValue(k, out var a)) { acts[k] = a = new Act { Schema = true }; start.Add(k); }
                a.Last = now;
                if (a.Refused != null) refused[k] = a.Refused;
            }
            // Over budget: the least recently asked go, but never one asked for in this request.
            var asked = new HashSet<string>(want.Select(w => w.ns + "|" + w.cls).Concat(schema.Select(n => "schema|" + n)), StringComparer.OrdinalIgnoreCase);
            foreach (var schemaKind in new[] { false, true })
                while (acts.Count(x => x.Value.Schema == schemaKind) > (schemaKind ? ActSchemaBudget : ActBudget))
                {
                    var old = acts.Where(x => x.Value.Schema == schemaKind && !asked.Contains(x.Key)).OrderBy(x => x.Value.Last).FirstOrDefault();
                    if (old.Key == null) break;
                    acts.Remove(old.Key); evicted.Add(old.Value);
                }
        }
        foreach (var a in evicted) a.Dispose();   // outside actLock: cancelling an MI operation can wait for a callback that wants it
        foreach (var k in start) _ = Task.Run(() => ActStart(k));   // answered at once; the count starts when WMI has the subscription
        // A class on the skip list, or that stopped being asked for here, is not in `want` and goes at the next idle check.
        var rates = new JsonObject();
        var events = new JsonArray();
        var spaceEvents = new JsonArray();
        int watching;
        double secs;
        lock (actLock)
        {
            foreach (var (k, a) in acts)
            {
                if (a.Schema || a.Spaces || a.Sub == null && !a.Starting && a.Refused == null) continue;
                if (a.C + a.D + a.M > 0) { rates[k] = new JsonObject { ["c"] = a.C, ["d"] = a.D, ["m"] = a.M }; a.C = a.D = a.M = 0; }
            }
            foreach (var e in actSchema) events.Add(e);
            actSchema.Clear();
            foreach (var e in actSpaces) spaceEvents.Add(e);
            actSpaces.Clear();
            watching = acts.Values.Count(a => a.Sub != null);
            secs = (now - actSince).TotalSeconds; actSince = now;
        }
        return (200, new JsonObject { ["since"] = Math.Round(secs, 1), ["watching"] = watching, ["rates"] = rates, ["schema"] = events, ["spaces"] = spaceEvents, ["refused"] = refused });
    }

    async Task ActStart(string k)
    {
        await actStarting.WaitAsync();
        try
        {
            Act? a;
            lock (actLock) { if (!acts.TryGetValue(k, out a) || a.Sub != null) return; a.Starting = true; }
            var i = k.IndexOf('|'); string ns = k[..i], cls = k[(i + 1)..];
            string wql;
            if (a.Spaces) { ns = "root"; wql = $"SELECT * FROM __NamespaceOperationEvent WITHIN {ActSchemaSec}"; }
            else if (a.Schema) { ns = cls; wql = $"SELECT * FROM __ClassOperationEvent WITHIN {ActSchemaSec}"; }
            else
            {
                try { if (Unreadable(ns, cls, CancellationToken.None) is { } why) { lock (actLock) { a.Refused = "skipped"; a.Starting = false; } return; } }
                catch (Exception ex) { lock (actLock) { a.Refused = ErrorCode(ex, 0, TimeoutSec); a.Starting = false; } return; }
                wql = $"SELECT * FROM __InstanceOperationEvent WITHIN {ActWithinSec} WHERE TargetInstance ISA '{cls}'";   // cls matched ClassName
            }
            var started = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var opts = new CimOperationOptions { Flags = CimOperationFlags.ReportOperationStarted };
            var made = Counted(actSession.SubscribeAsync(ns, "WQL", wql, opts).Subscribe(new Observer(
                r => { if (r == null) started.TrySetResult(null); else ActArrive(k, r); },
                ex => { if (!started.TrySetResult(ex)) lock (actLock) if (acts.TryGetValue(k, out var x)) { x.Refused = ErrorCode(ex, 0, TimeoutSec); x.Sub = null; } })), opts);
            try { await started.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSec)); } catch (Exception) { }
            started.TrySetResult(null);
            var err = started.Task.Result;
            bool mine;
            lock (actLock) { a.Starting = false; mine = err == null && acts.TryGetValue(k, out var x) && x == a && a.Sub == null; if (mine) a.Sub = made; else if (err != null) a.Refused = ErrorCode(err, 0, TimeoutSec); }
            if (!mine) made.Dispose();
        }
        finally { actStarting.Release(); }
    }

    void ActArrive(string k, CimSubscriptionResult r)
    {
        using var ev = r.Instance;
        if (ev == null) return;
        var t = ev.CimSystemProperties.ClassName;
        lock (actLock)
        {
            if (!acts.TryGetValue(k, out var a)) return;
            if (a.Spaces)
            {
                var kind = t == "__NamespaceCreationEvent" ? "created" : t == "__NamespaceDeletionEvent" ? "deleted" : null;
                // The event carries the new namespace as TargetNamespace (a __NAMESPACE object); TargetInstance is the instance events' name for it.
                var target = ev.CimInstanceProperties["TargetNamespace"]?.Value ?? ev.CimInstanceProperties["TargetInstance"]?.Value;
                if (kind == null || target is not CimInstance ti || ti.CimInstanceProperties["Name"]?.Value is not string nm) return;
                spaceQ.Enqueue((nm, kind == "created"));   // read and judged in Activity, outside this lock: Space() reads from WMI
            }
            else if (a.Schema)
            {
                var kind = t == "__ClassCreationEvent" ? "created" : t == "__ClassDeletionEvent" ? "deleted" : null;
                if (kind == null) return;
                // TargetClass is the class definition, an embedded object: MI .NET may hand it over as an instance or as a class.
                // Not seen on a device yet (a class has to be created while this runs, which needs an elevated shell).
                var name = ev.CimInstanceProperties["TargetClass"]?.Value switch
                {
                    CimInstance ci => ci.CimSystemProperties.ClassName,
                    CimClass cc => cc.CimSystemProperties.ClassName,
                    _ => null,
                };
                if (name == null) return;
                var ns = k[(k.IndexOf('|') + 1)..];
                if (name.StartsWith("__") || Skip.IsMatch(name) || !ClassName.IsMatch(name)) return;
                classCache.TryRemove(ns, out _); unreadable.TryRemove(ns, out _); parents.TryRemove(ns, out _);   // the class list is read again
                // WMI delivered each class event twice in the same instant (a lab VM, an elevated round): the same event as the last one is dropped.
                if (actSchema.Count > 0 && (string?)actSchema[^1]["ns"] == ns && (string?)actSchema[^1]["t"] == kind && (string?)actSchema[^1]["class"] == name) return;
                actSchema.Add(new JsonObject { ["ns"] = ns, ["t"] = kind, ["class"] = name });
                if (actSchema.Count > ActEvents) actSchema.RemoveAt(0);
            }
            else if (EventKinds.TryGetValue(t, out var kind)) { if (kind == "created") a.C++; else if (kind == "deleted") a.D++; else a.M++; }
        }
    }

    void ActDrop(string key) { Act? a; lock (actLock) acts.Remove(key, out a); a?.Dispose(); }

    // A namespace under root was created or deleted (from this host's own event; the self-test calls it too). Returns its path
    // when the list changed, else null: a name that isn't a plain name, one already in the list, one that doesn't answer, or
    // more than MaxNewSpaces are refused.
    internal bool Listed(string ns) => allowed.IsCompletedSuccessfully && allowed.Result.Contains(ns, StringComparer.OrdinalIgnoreCase);
    internal bool Answers(string ns) { try { using var o = Opts(2, CancellationToken.None); using var cc = session.GetClass(ns, "__SystemClass", o); return true; } catch (Exception) { return false; } }

    internal string? Space(string name, bool created)
    {
        if (!SpaceName.IsMatch(name)) return null;
        var path = @"root\" + name;
        if (!created) { classCache.TryRemove(path, out _); unreadable.TryRemove(path, out _); parents.TryRemove(path, out _); return newSpaces.TryRemove(path, out _) ? path : null; }
        if (newSpaces.Count >= MaxNewSpaces || newSpaces.ContainsKey(path) || allowed.IsCompletedSuccessfully && allowed.Result.Contains(path, StringComparer.OrdinalIgnoreCase)) return null;
        try { using var opts = Opts(2, CancellationToken.None); using var cc = session.GetClass(path, "__SystemClass", opts); }
        catch (Exception) { return null; }
        return newSpaces.TryAdd(path, 0) ? path : null;
    }

    void ActIdle() { bool stale; lock (actLock) stale = acts.Count > 0 && DateTime.UtcNow - actLast > TimeSpan.FromSeconds(ActIdleSec); if (stale) ActStop(); }

    void ActStop()
    {
        List<Act> old;
        lock (actLock) { old = [.. acts.Values]; acts.Clear(); actSchema.Clear(); actSpaces.Clear(); }
        foreach (var a in old) a.Dispose();
    }

    // Traffic: the same shape as an export's perf, with only the sections for namespaces this session serves.
    // A section that fails is left out.
    (int, JsonNode) Traffic(string[] allow, CancellationToken ct)
    {
        var perf = new JsonObject();
        if (Cimv2(allow)) Cimv2Traffic(perf, ct);
        foreach (var site in Sites(allow))
        {
            // ponytail: one read per site every SiteTrafficSec, not per poll. The numbers come from summary tables the site
            // refreshes every few minutes at most, and each read is SQL behind the SMS Provider. Shorten if a site needs fresher status.
            if (!siteTraffic.TryGetValue(site, out var hit) || DateTime.UtcNow - hit.at >= TimeSpan.FromSeconds(SiteTrafficSec))
            {
                var fresh = new JsonObject();
                SiteTraffic(site, fresh, ct);
                siteTraffic[site] = hit = (DateTime.UtcNow, fresh);
            }
            foreach (var e in hit.perf) perf[e.Key] = e.Value!.DeepClone();
        }
        return (200, new JsonObject { ["perf"] = perf });
    }

    List<Dictionary<string, object?>> Rows(string ns, string wql, CancellationToken ct)
    {
        using var opts = Opts(TimeoutSec, ct);   // the list is complete before it goes
        return [.. session.QueryInstances(ns, "WQL", wql, opts)
            .Select(i => { using (i) return i.CimInstanceProperties.ToDictionary(p => p.Name, p => (object?)p.Value); })];
    }
    static double N(object? v) => Convert.ToDouble(v ?? 0, CultureInfo.InvariantCulture);
    static string S(object? v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
    static JsonObject Entry(string metric, double load, List<JsonNode> top) =>
        new() { ["metric"] = metric, ["load"] = Math.Round(load, 1), ["top"] = new JsonArray([.. top]) };
    static double Max(List<JsonNode> top) => top.Count == 0 ? 0 : top.Max(t => (double)t["value"]!);

    // Get-CimCitySiteTraffic in CimShared.ps1: deployments in progress or failing, and deployed software updates that
    // devices are missing, keyed "<site namespace>|<class>". A section that fails is an error entry (TrafficError).
    internal void SiteTraffic(string site, JsonObject perf, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var ds = Rows(site, "SELECT * FROM SMS_DeploymentSummary", ct).Where(r => N(r["NumberTargeted"]) > 0).ToList();
            static double Share(Dictionary<string, object?> r) => (N(r["NumberInProgress"]) + N(r["NumberErrors"])) / N(r["NumberTargeted"]);
            var top = ds.OrderByDescending(Share).Take(5).Select(r => (JsonNode)new JsonObject { ["name"] = S(r["SoftwareName"]), ["value"] = Math.Round(100 * Share(r), 1) }).ToList();
            double targeted = ds.Sum(r => N(r["NumberTargeted"])), busy = ds.Sum(r => N(r["NumberInProgress"]) + N(r["NumberErrors"]));
            if (targeted > 0) perf[site + "|SMS_DeploymentSummary"] = Entry("Deployments in progress or failing %", 100 * busy / targeted, top);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { perf[site + "|SMS_DeploymentSummary"] = TrafficError(ex, sw.Elapsed.TotalSeconds); }
        sw.Restart();
        try
        {
            // IsDeployed is checked here, not in the query: 'IsDeployed=TRUE AND NumMissing>0' is a Generic failure from the SMS Provider on a real site.
            var top = Rows(site, "SELECT * FROM SMS_SoftwareUpdate WHERE NumMissing>0", ct).Where(r => r["IsDeployed"] is true && N(r["NumTotal"]) > 0)
                .OrderByDescending(r => N(r["NumMissing"]) / N(r["NumTotal"])).Take(5)
                .Select(r => (JsonNode)new JsonObject { ["name"] = S(r["LocalizedDisplayName"]), ["value"] = Math.Round(100 * N(r["NumMissing"]) / N(r["NumTotal"]), 1) }).ToList();
            if (top.Count > 0) perf[site + "|SMS_SoftwareUpdate"] = Entry("Devices missing deployed updates %", (double)top[0]["value"]!, top);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { perf[site + "|SMS_SoftwareUpdate"] = TrafficError(ex, sw.Elapsed.TotalSeconds); }
    }

    // New-CimCityTrafficError in CimShared.ps1: { error: { code, detail } } in place of metric, load and top.
    static JsonObject TrafficError(Exception ex, double elapsed)
    {
        var code = ErrorCode(ex, elapsed, TimeoutSec);
        return new() { ["error"] = new JsonObject { ["code"] = code, ["detail"] = code == "internal" ? ex.GetType().FullName : ex.Message } };
    }

    // Get-CimCityTraffic in CimShared.ps1. Formatted counters are a delta since the previous read, so the first read can be all zeros.
    void Cimv2Traffic(JsonObject perf, CancellationToken ct)
    {
        List<Dictionary<string, object?>> Q(string wql) => Rows(@"root\cimv2", wql, ct);
        try
        {
            double cores = Environment.ProcessorCount;
            var cpu = N(Q("SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'").FirstOrDefault()?["PercentProcessorTime"]);
            perf["Win32_Processor"] = Entry("CPU %", cpu, []);
            // Every process using CPU, busiest first (up to 50). Name is like msedge#3; IDProcess is its ProcessId.
            var top = Q("SELECT Name, IDProcess, PercentProcessorTime FROM Win32_PerfFormattedData_PerfProc_Process WHERE Name<>'_Total' AND Name<>'Idle'")
                .Select(r => (name: S(r["Name"]), pid: (int)N(r["IDProcess"]), value: Math.Round(N(r["PercentProcessorTime"]) / cores, 1)))
                .Where(r => r.value > 0).OrderByDescending(r => r.value).Take(50)
                .Select(r => (JsonNode)new JsonObject { ["name"] = r.name, ["pid"] = r.pid, ["value"] = r.value }).ToList();
            perf["Win32_Process"] = Entry("CPU %", cpu, top);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { }
        try
        {
            var top = Q("SELECT Name, PercentDiskTime FROM Win32_PerfFormattedData_PerfDisk_LogicalDisk WHERE Name<>'_Total'")
                .Select(r => (JsonNode)new JsonObject { ["name"] = S(r["Name"]), ["value"] = Math.Min(100, N(r["PercentDiskTime"])) }).ToList();
            perf["Win32_LogicalDisk"] = Entry("Disk time %", Max(top), top);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { }
        try
        {
            var top = Q("SELECT Name, BytesTotalPersec, CurrentBandwidth FROM Win32_PerfFormattedData_Tcpip_NetworkInterface WHERE CurrentBandwidth>0")
                .Select(r => (JsonNode)new JsonObject { ["name"] = S(r["Name"]), ["value"] = Math.Min(100, Math.Round(800 * N(r["BytesTotalPersec"]) / N(r["CurrentBandwidth"]), 1)) }).ToList();
            perf["Win32_NetworkAdapter"] = Entry("Bandwidth %", Max(top), top);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { }
        try
        {
            var os = Q("SELECT FreePhysicalMemory, TotalVisibleMemorySize FROM Win32_OperatingSystem")[0];
            double free = 1024 * N(os["FreePhysicalMemory"]), total = 1024 * N(os["TotalVisibleMemorySize"]);   // KB in WMI, bytes here
            var mem = Entry("Memory used %", 100 - 100 * free / total, []);
            mem["used"] = total - free; mem["total"] = total;
            perf["Win32_PhysicalMemory"] = mem;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { }
    }

    static JsonObject ClassJson(CimClass c)
    {
        var props = new JsonArray();
        foreach (var p in c.CimClassProperties)
        {
            var o = new JsonObject { ["n"] = p.Name, ["t"] = p.CimType.ToString(), ["k"] = p.Qualifiers["Key"] != null };
            if (!string.IsNullOrEmpty(p.ReferenceClassName)) o["r"] = p.ReferenceClassName;
            props.Add(o);
        }
        var q = c.CimClassQualifiers;
        return new JsonObject
        {
            ["n"] = c.CimSystemProperties.ClassName, ["s"] = c.CimSuperClassName, ["a"] = Abstract(c), ["as"] = q["Association"] != null,
            ["p"] = props, ["m"] = new JsonArray([.. c.CimClassMethods.Select(m => (JsonNode)m.Name)]),
        };
    }

    // Counts up to CountCap residents and returns the first max as plain rows. Shallow, so a parent class can't
    // reach a skip-list class (CIM_Product -> Win32_Product); filtered classes have no skip-list children.
    // skip pages: the rows after the first skip. where is a condition Instances built from a validated property and value.
    (int c, bool cx, JsonArray i) Read(string ns, string cls, int max, CancellationToken ct, bool keysOnly = false, int skip = 0, string? where = null)
    {
        using var opts = Opts(TimeoutSec, ct);   // the loop below ends the read before it goes
        opts.KeysOnly = keysOnly;
        IEnumerable<CimInstance> found;
        Filters.TryGetValue(cls, out var f);
        var cond = string.Join(" AND ", new[] { f, where }.Where(x => x != null));
        if (cond != "") found = session.QueryInstances(ns, "WQL", $"SELECT * FROM {cls} WHERE {cond}", opts);   // cls matched ClassName
        else { opts.Flags = CimOperationFlags.PolymorphismShallow; found = session.EnumerateInstances(ns, cls, opts); }
        var n = 0;
        var rows = new JsonArray();
        foreach (var inst in found)   // stops reading after CountCap: ConfigMgr classes can hold millions
        {
            using (inst)
                if (n >= skip && n < skip + max) rows.Add(Row(inst));
            if (++n >= CountCap) break;
        }
        return (n, n >= CountCap, rows);
    }

    internal static JsonObject Row(CimInstance inst, bool full = false)
    {
        var row = new JsonObject();
        foreach (var p in inst.CimInstanceProperties)
        {
            // A key is never cut, in a list row either: the page sends it back to open the resident (an MSFT_Partition ObjectId is over 200 characters).
            var v = Plain(p.Value, full || (p.Flags & CimFlags.Key) != 0);
            if (v is not null and not "") row[p.Name] = JsonSerializer.SerializeToNode(v, Json);
        }
        return row;
    }

    // ConvertTo-PlainValue: dates as ISO 8601, long strings cut at 200, arrays joined (first 8).
    // full (one resident, GET /api/instance): strings up to 1,000,000 characters, the first 50 of a list, and embedded
    // objects as text, e.g. SMS_CollectionRuleQuery{RuleName=All Systems; QueryID=1}.
    internal static object? Plain(object? v, bool full = false) => v switch
    {
        null => null,
        // 64-bit integers go as text: a JSON number above 2^53 is rounded in the page (SMS RecordID values are about 7.2e16).
        long or ulong => Convert.ToString(v, CultureInfo.InvariantCulture),
        CimInstance ci => full ? ci.CimSystemProperties.ClassName + "{" + string.Join("; ", Row(ci, true).Select(p => $"{p.Key}={p.Value!.GetValue<object>()}")) + "}" : null,
        DateTime d => d.ToString("o"),
        string s => s.Length > (full ? 1_000_000 : 200) ? s[..(full ? 1_000_000 : 200)] + "..." : s,
        ValueType => v,
        IEnumerable e => string.Join(", ", e.Cast<object?>().Take(full ? 50 : 8).Select(x => Convert.ToString(full ? Plain(x, true) : x, CultureInfo.InvariantCulture))),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture),
    };

    static (int, JsonNode) CimProblem(Exception ex, double elapsed, int timeout, string ns, string? cls)
    {
        var code = ErrorCode(ex, elapsed, timeout);
        return Problem(code, code == "internal" ? ex.GetType().FullName ?? "" : ex.Message, ns, cls);
    }

    // Get-CimCityErrorCode: Code from the MI result and the HRESULT; a read that ran its full limit is a timeout either way.
    static string ErrorCode(Exception ex, double elapsed, int timeout)
    {
        if (ex is OperationCanceledException) return "timeout";
        if (Cim(ex) is not { } ce) return "internal";
        var code = Code((int)ce.NativeErrorCode, Hr(ce));
        return code == "failed" && elapsed >= timeout ? "timeout" : code;
    }

    static CimException? Cim(Exception? e)
    {
        while (e != null && e is not CimException) e = e.InnerException;
        return e as CimException;
    }

    // Get-CimCityHr: the HRESULT in the error's ErrorData (error_Code), 0 when it has none.
    internal static uint Hr(Exception ex)
    {
        try { return Convert.ToUInt32(Cim(ex)?.ErrorData?.CimInstanceProperties["error_Code"]?.Value); } catch (Exception) { return 0; }
    }

    // ConvertTo-CimCityCode: from the MI result (2 AccessDenied, 3 InvalidNamespace, 5 InvalidClass, 6 NotFound) and the HRESULT,
    // never message text. MI has no timeout result: a timeout is Failed with a timeout HRESULT (TimeoutCode). An access-denied
    // HRESULT (WBEM_E_ACCESS_DENIED 0x80041003, E_ACCESSDENIED 0x80070005) is denied whatever the result says.
    // NotSupported (7) or WBEM_E_NOT_SUPPORTED (0x8004100C) is unsupported: the provider can't list the class, so it never will.
    internal static string Code(int native, uint hr) =>
        native == 2 || hr is 0x80041003 or 0x80070005 or 5 ? "denied" : native is 3 or 5 or 6 ? "notfound"
        : native == 7 || hr == 0x8004100C ? "unsupported" : TimeoutCode(hr) ? "timeout" : "failed";

    // Test-CimCityTimeoutCode: operation timed out, ERROR_TIMEOUT, and WBEM_S_TIMEDOUT (0x00040004), what a GetInstance
    // through the SMS Provider reports when it runs past the limit.
    internal static bool TimeoutCode(uint hr) => hr is 0x80338029 or 0x800705B4 or 0x00040004;

    internal static (int, JsonNode) Refuse(string code, string detail) => Problem(code, detail);
    static (int, JsonNode) Problem(string code, string detail, string? ns = null, string? cls = null)
    {
        var (status, title) = Problems[code];
        var o = new JsonObject
        {
            ["type"] = "https://cimcity.app/docs/live-contract/#" + code,
            ["title"] = title, ["status"] = status, ["detail"] = detail, ["code"] = code,
        };
        if (ns != null) o["ns"] = ns;
        if (cls != null) o["class"] = cls;
        o["requestId"] = Guid.NewGuid().ToString("n")[..12];
        return (status, o);
    }
}

// The Windows credential prompt (CredUI) for a machine that refused this account. The password goes from the prompt's
// buffer into a SecureString and the buffer is zeroed: it never reaches the page, a log or the disk.
static class Credentials
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info { public int cbSize; public IntPtr hwndParent; public string pszMessageText; public string pszCaptionText; public IntPtr hbmBanner; }
    [DllImport("credui.dll", CharSet = CharSet.Unicode)]
    static extern int CredUIPromptForWindowsCredentials(ref Info info, int authError, ref uint package, IntPtr inBuf, uint inSize, out IntPtr outBuf, out uint outSize, ref bool save, int flags);
    [DllImport("credui.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CredUnPackAuthenticationBuffer(int flags, IntPtr buf, uint size, [Out] char[]? user, ref int userLen, [Out] char[]? domain, ref int domainLen, [Out] char[]? pwd, ref int pwdLen);
    [DllImport("credui.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CredPackAuthenticationBuffer(int flags, string user, string pwd, IntPtr packed, ref uint size);
    const int Generic = 0x1;   // CREDUIWIN_GENERIC: a user name and a password, unpacked as text

    internal static CimCredential? Ask(IWin32Window owner, string machine)
    {
        var info = new Info { hwndParent = owner.Handle, pszCaptionText = "CimCity", pszMessageText = $"{machine} refused your account. Sign in with an account that is an administrator of {machine}." };
        info.cbSize = Marshal.SizeOf(info);
        uint package = 0;
        var save = false;
        if (CredUIPromptForWindowsCredentials(ref info, 5, ref package, IntPtr.Zero, 0, out var buf, out var size, ref save, Generic) != 0) return null;   // cancelled
        try { return Unpack(buf, size) is { } c ? new CimCredential(PasswordAuthenticationMechanism.Default, c.domain, c.user, c.pwd) : null; }
        finally { Free(buf, size); }
    }

    static void Free(IntPtr buf, uint size) { for (var i = 0; i < size; i++) Marshal.WriteByte(buf, i, 0); Marshal.FreeCoTaskMem(buf); }

    // The prompt's buffer as domain, user and password: DOMAIN\user typed with no domain of its own is split.
    internal static (string domain, string user, System.Security.SecureString pwd)? Unpack(IntPtr buf, uint size)
    {
        int u = 0, d = 0, p = 0;
        CredUnPackAuthenticationBuffer(0, buf, size, null, ref u, null, ref d, null, ref p);   // asks for the lengths
        char[] user = new char[u], domain = new char[d], pwd = new char[p];
        try
        {
            if (!CredUnPackAuthenticationBuffer(0, buf, size, user, ref u, domain, ref d, pwd, ref p)) return null;
            static string Text(char[] c, int n) { var s = new string(c, 0, Math.Min(n, c.Length)); var z = s.IndexOf('\0'); return z < 0 ? s : s[..z]; }
            string name = Text(user, u), dom = Text(domain, d);
            if (dom.Length == 0 && name.Split('\\', 2) is [var a, var b]) (dom, name) = (a, b);
            var secure = new System.Security.SecureString();
            for (var i = 0; i < Math.Min(p, pwd.Length) && pwd[i] != '\0'; i++) secure.AppendChar(pwd[i]);
            secure.MakeReadOnly();
            return (dom, name, secure);
        }
        finally { Array.Clear(pwd); }
    }

    // The self-test's round trip: a buffer packed as the prompt packs one, then unpacked.
    internal static (string domain, string user, string pwd)? RoundTrip(string user, string pwd)
    {
        uint size = 0;
        CredPackAuthenticationBuffer(0, user, pwd, IntPtr.Zero, ref size);
        var buf = Marshal.AllocCoTaskMem((int)size);
        try
        {
            if (!CredPackAuthenticationBuffer(0, user, pwd, buf, ref size) || Unpack(buf, size) is not { } c) return null;
            var p = Marshal.SecureStringToGlobalAllocUnicode(c.pwd);
            try { return (c.domain, c.user, Marshal.PtrToStringUni(p)!); } finally { Marshal.ZeroFreeGlobalAllocUnicode(p); }
        }
        finally { Free(buf, size); }
    }
}
