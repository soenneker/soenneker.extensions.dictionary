using System;

namespace Soenneker.Extensions.Dictionary.Tests;

internal sealed class ConversionTarget
{
    public decimal Total { get; set; } = 1m;
    public bool Enabled { get; set; } = true;
    public long? Count { get; set; } = 5;
    public int Rejected { set => throw new InvalidOperationException(); }
}
