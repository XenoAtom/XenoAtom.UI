// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>
/// The last exceptions and warnings of an application, also from before somebody has asked. It lives on the UI thread, and costs nothing until something is wrong.
/// </summary>
internal sealed class MessageLog
{
    private const int MaxMessages = 50;
    private const int MaxFrames = 8;
    private const int MaxCauses = 4;
    private const int MaxLength = 3000;

    private static readonly ConditionalWeakTable<Application, MessageLog> s_logs = [];

    private readonly Application _application;
    private readonly List<Message> _messages = [];
    private int _omitted;

    /// <summary>Gets the number of all messages until now.</summary>
    public long Total { get; private set; }

    private MessageLog(Application application)
    {
        _application = application;
        application.Noticed += Add;
        AppInspector.Get(application).RememberSecrets();
    }

    /// <summary>Gets the log of an application, which begins with the first call.</summary>
    public static MessageLog Get(Application application) => s_logs.GetValue(application, static application => new MessageLog(application));

    /// <summary>Writes the messages, the oldest one first, and tells how many older ones are not kept. What has become a secret since then is not told.</summary>
    public (List<string> Lines, int Omitted) Write(AppInspector inspector) => inspector.Read(_ =>
    {
        var lines = new List<string>();
        foreach (var message in _messages)
        {
            var count = message.Count == 1 ? "" : string.Create(CultureInfo.InvariantCulture, $" ({message.Count} times)");
            lines.Add($"{message.Time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}{count} {(inspector.QuotesSecret(message.Text) ? message.WithoutTexts : message.Text)}");
        }

        return (lines, _omitted);
    });

    /// <summary>Writes the newest message, or <see langword="null"/> when there is none.</summary>
    public string? WriteLast(AppInspector inspector) => _messages is [.., var last] ? inspector.Read(_ => inspector.QuotesSecret(last.Text) ? last.WithoutTexts : last.Text) : null;

    private void Add(string? text, Exception? exception)
    {
        // To write an exception runs its code, which can fail. Its type can always be told.
        var withoutTexts = $"{exception?.GetType().FullName ?? "Warning"}. Nothing else of it can be written.";
        string all;
        try
        {
            withoutTexts = Describe(text is null || exception is null ? null : "A part of a window has failed. ", exception, hasTexts: false);
            all = Describe(exception is null ? $"Warning: {text}" : text is null ? null : $"{text} has failed. ", exception, hasTexts: true);

            // What is cut off can end in the middle of a secret, so the whole text counts.
            if (AppInspector.Get(_application).QuotesSecret($"{text}\n{exception}"))
            {
                all = withoutTexts;
            }
        }
        catch (Exception)
        {
            // This runs while the application handles an error, which this one must not hide.
            all = withoutTexts;
        }

        Total++;
        var now = _application.TimeProvider.GetLocalNow();
        if (_messages is [.., var last] && last.Text == all)
        {
            // A function that fails in each frame does not push out what has led to it.
            _messages[^1] = last with { Time = now, Count = last.Count + 1 };
            return;
        }

        if (_messages.Count == MaxMessages)
        {
            _messages.RemoveAt(0);
            _omitted++;
        }

        _messages.Add(new Message(now, all, withoutTexts, 1));
    }

    /// <summary>Writes an exception with its causes, and where it was thrown. The frames of the system say little, and are left out.</summary>
    private static string Describe(string? start, Exception? exception, bool hasTexts)
    {
        var text = new StringBuilder(start);
        if (exception is null)
        {
            return hasTexts ? InspectedApp.Cut(text.ToString(), MaxLength)! : "Warning: its text is not told, because it has the text of a secret.";
        }

        var causes = 0;
        for (var current = exception; current is not null && causes < MaxCauses; current = current.InnerException, causes++)
        {
            text.Append(causes == 0 ? "" : "\ncaused by ").Append(current.GetType().FullName);
            text.Append(hasTexts ? $": {InspectedApp.Cut(current.Message, MaxLength / MaxCauses)}" : ". Its message is not told, because it has the text of a secret.");
            var frames = 0;
            foreach (var line in current.StackTrace?.Split('\n') ?? [])
            {
                var frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal) && !frame.StartsWith("at System.", StringComparison.Ordinal) && frames++ < MaxFrames)
                {
                    text.Append("\n  ").Append(frame);
                }
            }
        }

        return InspectedApp.Cut(text.ToString(), hasTexts ? MaxLength * 2 : MaxLength)!;
    }

    private sealed record Message(DateTimeOffset Time, string Text, string WithoutTexts, int Count);
}
