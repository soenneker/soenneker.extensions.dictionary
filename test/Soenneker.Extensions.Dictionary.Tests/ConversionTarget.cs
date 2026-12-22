using System;

namespace Soenneker.Extensions.Dictionary.Tests;

internal sealed class ConversionTarget
{
    public decimal Total { get; set; } = 1m;
    public bool Enabled { get; set; } = true;
    public long? Count { get; set; } = 5;
    public byte? Code { get; set; } = 42;
    public char Letter { get; set; } = 'x';
    public DayOfWeek Day { get; set; } = DayOfWeek.Friday;
    public DateTime Date { get; set; } = DateTime.UnixEpoch;
    public int Rejected { set => throw new InvalidOperationException(); }
}
