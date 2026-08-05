using System.Collections.Generic;
using System.Text;

// Namespace warning: this folder and namespace are "Encodings", PLURAL -- deliberately, as a
// correction to what a singular "DbfTools.Encoding" namespace would do. A namespace named
// DbfTools.Encoding would make the simple name "Encoding" resolve to that namespace instead of
// System.Text.Encoding from every file inside it, producing CS0118 ("Encoding" is a namespace but
// is used like a type) on this very class's base-class clause. Do not rename the folder or
// namespace to the singular form.
namespace DbfTools.Encodings
{
    /// <summary>
    /// A minimal, table-driven single-byte <see cref="Encoding"/> subclass. The entire decode/encode
    /// behavior is two lookup tables built once at construction: a <c>char[256]</c> forward table
    /// (byte -&gt; char) and a <see cref="Dictionary{TKey,TValue}"/> reverse table (char -&gt; byte)
    /// built from it.
    /// </summary>
    /// <remarks>
    /// The inherited <see cref="Encoding.EncoderFallback"/> and <see cref="Encoding.DecoderFallback"/>
    /// properties are settable but inert -- this type never consults them. Decode is a bounds-free
    /// array index (the operand is a <see cref="byte"/>, which can never exceed 255, so every index
    /// is in range by construction) and encode always falls back to <c>0x3F</c> ('?') for a char not
    /// present in the table. A caller who assigns a custom fallback to either property will see no
    /// effect; this is a deliberate design choice (over-engineering a read-only parser's fallback
    /// behavior was rejected), not an oversight.
    /// </remarks>
    internal sealed class SingleByteEncoding : Encoding
    {
        private readonly char[] _forward;
        private readonly Dictionary<char, byte> _reverse;
        private readonly int _codePage;
        private readonly string _webName;
        private readonly string _encodingName;

        /// <summary>
        /// Initializes a new instance of the <see cref="SingleByteEncoding"/> class from a full
        /// 256-entry forward table plus the metadata a generic <see cref="Encoding"/> consumer
        /// expects.
        /// </summary>
        /// <param name="table">
        /// The byte -&gt; char forward table. Must cover the full 0x00-0xFF range (256 entries).
        /// </param>
        /// <param name="codePage">The codepage number reported by <see cref="CodePage"/>.</param>
        /// <param name="webName">The IANA web name reported by <see cref="WebName"/>.</param>
        /// <param name="encodingName">The human-readable name reported by <see cref="EncodingName"/>.</param>
        internal SingleByteEncoding(char[] table, int codePage, string webName, string encodingName)
        {
            _forward = table;
            _codePage = codePage;
            _webName = webName;
            _encodingName = encodingName;

            // Populated in table order using Add, not indexer assignment: Add throws on a duplicate
            // key, which turns a future non-bijective table addition into a loud, build-time-
            // discoverable failure instead of a silent overwrite. All three tables shipped this
            // milestone (cp1252/cp437/cp850) are bijective over 0x00-0xFF with zero collisions, so
            // this never fires today -- kept for the growth path, not because the ambiguity is live.
            _reverse = new Dictionary<char, byte>(256);
            for (int b = 0; b < 256; b++)
            {
                _reverse.Add(_forward[b], (byte)b);
            }
        }

        public override int GetByteCount(char[] chars, int index, int count)
        {
            return count;
        }

        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            for (int i = 0; i < charCount; i++)
            {
                byte b;
                if (!_reverse.TryGetValue(chars[charIndex + i], out b))
                {
                    b = 0x3F; // '?' -- unmappable char, matching what .NET's own codepage encoders emit.
                }

                bytes[byteIndex + i] = b;
            }

            return charCount;
        }

        public override int GetCharCount(byte[] bytes, int index, int count)
        {
            return count;
        }

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            for (int i = 0; i < byteCount; i++)
            {
                // The operand is a byte, which cannot exceed 255, so this index is always in range --
                // no bounds check is reachable here.
                chars[charIndex + i] = _forward[bytes[byteIndex + i]];
            }

            return byteCount;
        }

        public override int GetMaxByteCount(int charCount)
        {
            // Matches the BCL's own defensive +1 headroom for a buffer-sizing consumer, even though
            // this design's encode never expands beyond 1 byte per char.
            return charCount + 1;
        }

        public override int GetMaxCharCount(int byteCount)
        {
            return byteCount;
        }

        public override int CodePage => _codePage;

        public override string WebName => _webName;

        public override string EncodingName => _encodingName;

        public override bool IsSingleByte => true;
    }
}
