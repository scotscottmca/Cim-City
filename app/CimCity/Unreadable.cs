using System;

enum Mark { Fence, Roadworks }

// Why a namespace or class can't be read (statement 17): fenced off when this user isn't allowed to, roadworks for anything else.
sealed record Unreadable(Mark Mark, string Sign, string Reason)
{
    public static Unreadable From(Exception e) => new(Mark.Roadworks, "", "");
    public static Unreadable From(int native, uint hr, string message) => new(Mark.Roadworks, "", "");
}
