// 
// Copyright SmartFormat Project maintainers and contributors.
// Licensed under the MIT license.

using System;
using System.Text;
using SmartFormat.ZString;
using SmartFormat.Core.Extensions;
using SmartFormat.Pooling.ObjectPools;
using SmartFormat.Pooling.SmartPools;

namespace SmartFormat.Core.Output;

/// <summary>
/// Wraps <see cref="ZStringBuilder"/> so that it can be used for output.
/// <see cref="ZStringOutput"/> is used for the default output.
/// </summary>
/// <remarks>
/// <para>
/// Note: Pooling <see cref="ZStringOutput"/> would keep its <see cref="ZStringBuilder"/> and the rented char buffer
/// alive between calls. The buffer is only returned to the shared ArrayPool by <c>Dispose</c>.
/// </para>
/// <see cref="StringBuilder"/>, <see cref="ZStringBuilder"/>,
/// <see cref="UnicodeEncoding"/> and <see langword="string"/> objects also use <b>UTF-16</b> encoding to store characters.
/// </remarks>
public class ZStringOutput : IOutput, IDisposable
{
    // Not pooled: there is no measurable speed gain, and a pooled instance would keep its char buffer alive between calls.

    /// <summary>
    /// Returns the <see cref="ZStringBuilder"/> used for output.
    /// </summary>
    internal ZStringBuilder Output { get; }

    /// <summary>
    /// Creates a new instance of <see cref="ZStringOutput"/>.
    /// </summary>
    public ZStringOutput()
    {
        Output = ZStringBuilderUtilities.CreateZStringBuilder();
    }

    /// <summary>
    /// Creates a new instance of <see cref="ZStringOutput"/> with the given initial capacity.
    /// </summary>
    /// <param name="capacity">The estimated capacity required. This will reduce or avoid incremental buffer increases.</param>
    public ZStringOutput(int capacity)
    {
        Output = ZStringBuilderUtilities.CreateZStringBuilder(capacity);
    }

    /// <summary>
    /// Creates a new instance of <see cref="ZStringOutput"/> using the given <see cref="ZStringBuilder"/>.
    /// </summary>
    public ZStringOutput(ZStringBuilder stringBuilder)
    {
        Output = stringBuilder;
    }

    ///<inheritdoc/>
    public void Write(string text, IFormattingInfo? formattingInfo = null)
    {
        Write(text.AsSpan(), formattingInfo);
    }

    ///<inheritdoc/>
    public void Write(ReadOnlySpan<char> text, IFormattingInfo? formattingInfo = null)
    {
        Output.Append(text);
    }

    ///<inheritdoc/>
    public void Write(ZStringBuilder stringBuilder, IFormattingInfo? formattingInfo = null)
    {
        Write(stringBuilder.AsSpan(), formattingInfo);
    }

    /// <summary>
    /// Clears the <see cref="StringBuilder"/> used to create the output.
    ///  <para>This method gets called by <see cref="StringOutputPool"/> <see cref="PoolPolicy{T}.ActionOnReturn"/>.</para>
    /// </summary>
    public void Clear()
    {
        Output.Clear();
    }

    /// <summary>
    /// Returns the string result of the <see cref="ZStringBuilder"/>.
    /// </summary>
    public override string ToString()
    {
        return Output.ToString();
    }

    /// <summary>
    /// Disposes resources of <see cref="ZStringOutput"/>.
    /// </summary>
    /// <param name="disposing"></param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Output.Dispose();
        }
    }

    /// <summary>
    /// Disposes resources of <see cref="ZStringOutput"/>.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}
