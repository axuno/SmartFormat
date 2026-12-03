// 
// Copyright SmartFormat Project maintainers and contributors.
// Licensed under the MIT license.

namespace SmartFormat.Core.Parsing;

/// <summary>
/// A bounds-checked reader over the input format.
/// The position is <see cref="ParserState.IndexContainer.Current"/>, so the cursor and the index always agree.
/// </summary>
internal readonly struct InputCursor
{
    private readonly string _input;
    private readonly ParserState.IndexContainer _index;

    public InputCursor(string input, ParserState.IndexContainer index)
    {
        _input = input;
        _index = index;
    }

    /// <summary>
    /// The input format the cursor reads from.
    /// </summary>
    public string Input => _input;

    /// <summary>
    /// The current position within the input format.
    /// </summary>
    public int Position => _index.Current;

    /// <summary>
    /// <see langword="true"/>, if the position is at or beyond the end of the input format.
    /// </summary>
    public bool IsAtEnd => _index.Current >= _input.Length;

    /// <summary>
    /// The character at the current position. Must not be read when <see cref="IsAtEnd"/> is <see langword="true"/>.
    /// </summary>
    public char Current => _input[_index.Current];

    /// <summary>
    /// Reads the character at the given offset from the current position.
    /// </summary>
    /// <returns><see langword="false"/>, if the offset is outside the input format.</returns>
    public bool TryPeek(int offset, out char value)
    {
        var index = _index.Current + offset;
        if (index >= 0 && index < _input.Length)
        {
            value = _input[index];
            return true;
        }

        value = '\0';
        return false;
    }

    /// <summary>
    /// <see langword="true"/>, if the character at the given offset equals <paramref name="expected"/>.
    /// </summary>
    public bool Is(int offset, char expected)
    {
        return TryPeek(offset, out var value) && value == expected;
    }

    /// <summary>
    /// Moves the position forward, but not beyond the end of the input format.
    /// </summary>
    public void Advance(int count = 1)
    {
        var next = _index.Current + count;
        _index.Current = next < _input.Length ? next : _input.Length;
    }
}
