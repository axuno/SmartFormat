// 
// Copyright SmartFormat Project maintainers and contributors.
// Licensed under the MIT license.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using SmartFormat.Core.Settings;
using SmartFormat.Pooling.ObjectPools;
using SmartFormat.Pooling.SmartPools;
using SmartFormat.ZString;

namespace SmartFormat.Core.Parsing;

/// <summary>
/// A placeholder is the part of a format string between the {braces}.
/// </summary>
/// <example>
/// For example, in "{Items.Length,-10:choose(1|2|3):one|two|three}",
/// the <see cref="Alignment" />s is "-10",
/// the <see cref="Selector" />s are "Items" and "Length", separated by the dot "Operator".
/// the <see cref="FormatterName" /> is "choose",
/// the <see cref="FormatterOptionsRaw" /> is "1|2|3",
/// and the <see cref="Format" /> is "one|two|three".
/// </example>
public class Placeholder : FormatItem
{
    private string? _formatterNameCache;
    private string? _formatterOptionsCache;
    private string? _formatterOptionsRawCache;
    private string? _toStringCache;
    private readonly List<Selector> _selectors = new();

    #region: Create, initialize, return to pool :

    /// <summary>
    /// CTOR for object pooling.
    /// Immediately after creating the instance, an overload of 'Initialize' must be called.
    /// </summary>
    public Placeholder()
    {
        // Inserted for clarity and documentation
    }

    /// <summary>
    /// Initializes the instance of <see cref="Placeholder"/>.
    /// </summary>
    /// <param name="parent">The parent <see cref="Format"/> of the placeholder</param>
    /// <param name="startIndex">The index inside the input string, where the placeholder starts.</param>
    /// <param name="nestedDepth">The nesting level of this placeholder.</param>
    /// <returns>This <see cref="Placeholder"/> instance.</returns>
    public Placeholder Initialize (Format parent, int startIndex, int nestedDepth)
    {
        base.Initialize(parent.SmartSettings, parent, parent.BaseString, startIndex, parent.EndIndex);
            
        // inherit alignment
        if (parent.ParentPlaceholder != null) Alignment = parent.ParentPlaceholder.Alignment;
        NestedDepth = nestedDepth;
        FormatterNameStartIndex = startIndex;
        FormatterNameLength = 0;
        FormatterOptionsStartIndex = startIndex;
        FormatterOptionsLength = 0;
            
        return this;
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();

        _formatterNameCache = null;
        _formatterOptionsCache = null;
        _formatterOptionsRawCache = null;
        _toStringCache = null;

        NestedDepth = 0;
        Alignment = 0;
        FormatterNameStartIndex = 0;
        FormatterNameLength = 0;
        FormatterOptionsStartIndex = 0;
        FormatterOptionsLength = 0;
    }

    /// <summary>
    /// Return items we own to the object pools.
    /// <para>This method gets called by <see cref="LiteralTextPool"/> <see cref="PoolPolicy{T}.ActionOnReturn"/>.</para>
    /// </summary>
    public void ReturnToPool()
    {
        Clear();

        if (Format != null)
        {
            FormatPool.Instance.Return(Format);
            Format = null;
        }

        foreach (var selector in Selectors)
        {
            selector.Clear();
            SelectorPool.Instance.Return(selector);
        }
        Selectors.Clear();
    }

    #endregion

    /// <summary>
    /// Gets the parent <see cref="Parsing.Format"/>.
    /// </summary>
    public Format Parent => (Format) ParentFormatItem!; // never null after Initialize(...)

    /// <summary>
    /// Gets or sets the nesting level the <see cref="Placeholder"/>.
    /// </summary>
    public int NestedDepth { get; set; }

    /// <summary>
    /// Gets a list of all <see cref="Selector"/> within the <see cref="Placeholder"/>.
    /// </summary>
    internal List<Selector> Selectors => _selectors;

    /// <summary>
    /// Gets an <see cref="IReadOnlyList{T}"/> of all <see cref="Selector"/>s within the <see cref="Placeholder"/>.
    /// </summary>
    public IReadOnlyList<Selector> GetSelectors()
    {
        return _selectors.AsReadOnly();
    }

    /// <summary>
    /// Add a new <see cref="Selector"/> to the list <see cref="Selectors"/>.
    /// If the <see cref="Selector"/> has an alignment operator, the <see cref="Alignment"/> will be set.
    /// </summary>
    /// <param name="selector">The <see cref="Selector"/> to add.</param>
    internal void AddSelector(Selector selector)
    {
        // 1. The operator character must have a value, usually ','
        // 2. The alignment is an integer value
        if (selector.OperatorLength > 0 
            && selector.Operator[0] == ParserSettings.AlignmentOperator 
            && int.TryParse(selector.RawText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var alignment))
        {
            Alignment = alignment;
        }

        _selectors.Add(selector);
    }

    /// <summary>
    /// Gets or sets the <see cref="Alignment"/> of the result string,
    /// used like with string.Format("{0,-10}"), where -10 is the alignment.
    /// </summary>
    public int Alignment { get; internal set; }
        
    /// <summary>
    /// Gets or sets the start index of the <see cref="FormatterName"/> within the <see cref="FormatItem.BaseString"/>
    /// </summary>
    internal int FormatterNameStartIndex { get; set; }

    /// <summary>
    /// Gets or sets the length of the <see cref="FormatterName"/> within the <see cref="FormatItem.BaseString"/>
    /// </summary>
    internal int FormatterNameLength { get; set; }

    /// <summary>
    /// Gets or sets the start index of the <see cref="FormatterOptions"/> within the <see cref="FormatItem.BaseString"/>
    /// </summary>
    internal int FormatterOptionsStartIndex { get; set; }

    /// <summary>
    /// Gets or sets the length of the <see cref="FormatterOptions"/> within the <see cref="FormatItem.BaseString"/>
    /// </summary>
    internal int FormatterOptionsLength { get; set; }
        
    /// <summary>
    /// Gets the name of the formatter.
    /// </summary>
    public string FormatterName => _formatterNameCache ??= BaseString.Substring(FormatterNameStartIndex, FormatterNameLength);

    /// <summary>
    /// Gets the formatter option string unescaped.
    /// To get the raw formatter option string, <see cref="FormatterOptionsRaw"/>.
    /// </summary>
    public string FormatterOptions
    {
        get
        {
            if (_formatterOptionsCache != null) return _formatterOptionsCache;
            if (Length == 0) _formatterOptionsCache = string.Empty;

            // The *default* max array length of ArrayPool<char>.Shared is 1,048,576
            // but renting more will still return the size we need.
            var pool = ArrayPool<char>.Shared;
            var resultBuffer = pool.Rent(Length);

            try
            {
                _formatterOptionsCache = EscapedLiteral
                    .UnEscapeCharLiterals(SmartSettings.Parser.CharLiteralEscapeChar,
                        BaseString.AsSpan(FormatterOptionsStartIndex, FormatterOptionsLength), true,
                        SmartSettings.Parser.ConvertCharacterStringLiterals, resultBuffer).ToString();

            }
            finally
            {
                pool.Return(resultBuffer);
            }

            return _formatterOptionsCache;
        }
    }

    /// <summary>
    /// Gets the raw formatter option string as in the input format string (unescaped).
    /// </summary>
    public string FormatterOptionsRaw => _formatterOptionsRawCache ??= BaseString.Substring(FormatterOptionsStartIndex, FormatterOptionsLength);
        
    /// <summary>
    /// Gets or sets the <see cref="Format"/> of the <see cref="Placeholder"/>.
    /// </summary>
    public Format? Format { get; set; }

    /// <summary>
    /// Gets the string representation of the <see cref="Placeholder"/> with all parsed components.
    /// </summary>
    /// <returns>The string representation of the <see cref="Placeholder"/> with all parsed components.</returns>
    public override string ToString()
    {
        if (_toStringCache != null) return _toStringCache;

        using var buffer = new ZCharArray(Length + 2); // +2 for the braces

        buffer.Write(ParserSettings.PlaceholderBeginChar);
        foreach (var s in Selectors)
        {
            // alignment operators will be appended later
            if (s.Operator.Length > 0 && s.Operator[0] == ParserSettings.AlignmentOperator) continue;

            var selectorSpan = s.BaseString.AsSpan(s.OperatorStartIndex, s.EndIndex - s.OperatorStartIndex);
            buffer.Write(selectorSpan);
        }
        if (Alignment != 0)
        {
            buffer.Write(ParserSettings.AlignmentOperator);
            buffer.Write(Alignment.ToString(CultureInfo.InvariantCulture));
        }

        if (FormatterName != string.Empty)
        {
            buffer.Write(ParserSettings.FormatterNameSeparator);
            buffer.Write(FormatterName);

            if (FormatterOptions != string.Empty)
            {
                buffer.Write(ParserSettings.FormatterOptionsBeginChar);
                buffer.Write(FormatterOptions);
                buffer.Write(ParserSettings.FormatterOptionsEndChar);
            }
        }

        if (Format != null)
        {
            buffer.Write(ParserSettings.FormatterNameSeparator);
            buffer.Write(Format.AsSpan());
        }

        buffer.Write(ParserSettings.PlaceholderEndChar);

#if NETSTANDARD2_1 || NET6_0_OR_GREATER
        _toStringCache = new string(buffer.GetSpan());
#else
        _toStringCache = buffer.GetSpan().ToString();
#endif
        return _toStringCache;
    }
}
