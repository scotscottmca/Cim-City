using System;
using Microsoft.Management.Infrastructure;

enum Mark { Fence, Roadworks }

// Why a namespace or class can't be read (statement 17): fenced off when this user isn't allowed to, roadworks for anything
// else. The sign is short, the reason is the full text.
sealed record Unreadable(Mark Mark, string Sign, string Reason)
{
    public static Unreadable From(Exception e) => e switch
    {
        NotReadException => new(Mark.Roadworks, "Not read: reading it could change this device", e.Message),
        TimeoutException => new(Mark.Roadworks, "Couldn't read: timed out", e.Message),
        UnauthorizedAccessException => From(2, 0, e.Message),
        CimException c => From((int)c.NativeErrorCode, HResult(c), c.Message),
        _ => From(1, 0, e.Message)
    };

    // From MI's result code and the HRESULT, never the message, which is in Windows' language. MI has no result for a timeout.
    public static Unreadable From(int native, uint hr, string message)
    {
        // Access denied (WMI's, Windows' and Win32's), and a privilege this user doesn't hold.
        if (native == 2 || hr is 0x80041003 or 0x80070005 or 5 or 0x80041062) return new(Mark.Fence, "Fenced off: you don't have permission", message);
        var why = hr switch
        {
            0x80338029 or 0x800705B4 or 0x00040004 => "timed out",
            0x8004100C or 0x80041024 => "its provider doesn't support it",
            0x80041004 or 0x80041011 or 0x80041013 or 0x80041014 => "its provider failed",   // failed, not found, didn't load, didn't start
            _ => native switch { 7 => "its provider doesn't support it", 3 or 5 or 6 => "it's no longer there", _ => "an error" }
        };
        return new(Mark.Roadworks, $"Couldn't read: {why}", message);
    }

    static uint HResult(CimException e)
    {
        try { return Convert.ToUInt32(e.ErrorData?.CimInstanceProperties["error_Code"]?.Value); }
        catch (Exception x) when (x is InvalidCastException or FormatException or OverflowException or CimException) { return 0; }
    }
}

// Thrown instead of a read that could change the device (statement 48).
sealed class NotReadException(string message) : Exception(message);
