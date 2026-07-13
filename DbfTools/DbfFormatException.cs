namespace DbfTools
{
    /// <summary>
    /// Enumerates the specific structural defects that can be detected while parsing a DBF file's
    /// header, field descriptors, or record data. Paired with <see cref="DbfFormatException"/> so a
    /// caller can distinguish, for example, a truncated file from an offset-corrupt one.
    /// </summary>
    /// <remarks>
    /// This enum is append-only forever: new members may be added at the end, but existing members
    /// must never be reordered or removed once shipped.
    /// </remarks>
    public enum DbfFormatReason
    {
        /// <summary>
        /// Fewer than 32 bytes were available in the file to marshal the fixed-size DBF header.
        /// </summary>
        FileTooShortForHeader,

        /// <summary>
        /// The end of the stream was reached while reading field descriptors, before the 0x0D
        /// terminator byte that marks the end of the field descriptor array was found.
        /// </summary>
        MissingFieldDescriptorTerminator,

        /// <summary>
        /// The header's declared header length is less than the minimum valid value of 32 bytes.
        /// </summary>
        InvalidHeaderLength,

        /// <summary>
        /// The header's declared record length is unusable: either it is zero or negative, or it is
        /// smaller than the total bytes the file's own field descriptors declare for a single record
        /// (a record buffer that cannot hold the fields it is supposed to contain).
        /// </summary>
        InvalidRecordLength,

        /// <summary>
        /// A read of record data returned fewer bytes than the record length declared in the header,
        /// indicating the file was truncated mid-record.
        /// </summary>
        TruncatedRecordData,

        /// <summary>
        /// A column mapped to a declared property on the target type has a field type byte that the
        /// parser does not know how to convert (for example, Memo fields).
        /// </summary>
        UnsupportedFieldType,

        /// <summary>
        /// The file ended part-way through a 32-byte field descriptor. Distinct from
        /// <see cref="TruncatedRecordData"/>, which concerns the record block: this defect is in the
        /// header's field descriptor array and no record was involved.
        /// </summary>
        TruncatedFieldDescriptor,

        /// <summary>
        /// The header's declared record count is negative. The field is a signed 32-bit integer, so a
        /// negative value is representable on disk; left unchecked it makes the record loop run zero
        /// times, returning an empty result that is indistinguishable from a legitimately empty table.
        /// </summary>
        InvalidRecordCount,

        /// <summary>
        /// A field descriptor declares a column name that is blank, or that another column in the same
        /// file already uses. Real DBF files in the wild do contain duplicate column names; a
        /// <see cref="System.Data.DataTable"/> cannot represent them.
        /// </summary>
        DuplicateFieldName
    }

    /// <summary>
    /// Thrown when a DBF file was opened successfully but its bytes do not parse as a structurally
    /// valid DBF file. This exception means the parser reached a defect in the file's own format —
    /// not that the file could not be opened. IO-layer failures such as a missing file or an access
    /// denial surface as their own native exception types (for example
    /// <see cref="System.IO.FileNotFoundException"/> or <see cref="System.UnauthorizedAccessException"/>)
    /// rather than being wrapped here.
    /// </summary>
    /// <remarks>
    /// Derives directly from <see cref="Exception"/> rather than
    /// <see cref="System.IO.InvalidDataException"/>: on modern .NET,
    /// <see cref="System.IO.InvalidDataException"/> is a sealed type and cannot be subclassed
    /// (verified empirically on net8.0 and net10.0 — <c>typeof(InvalidDataException).IsSealed</c>
    /// is <c>true</c>). Deriving from <see cref="Exception"/> preserves the design intent that
    /// motivated <see cref="System.IO.InvalidDataException"/> in the first place: this type does
    /// NOT derive from <see cref="System.IO.IOException"/>, so a caller's
    /// <c>catch (IOException)</c> will not accidentally swallow a format defect.
    /// </remarks>
    public sealed class DbfFormatException : Exception
    {
        /// <summary>
        /// Gets the specific structural defect that caused this exception.
        /// </summary>
        /// <value>One of the <see cref="DbfFormatReason"/> members describing the detected defect.</value>
        public DbfFormatReason Reason { get; }

        /// <summary>
        /// Gets the byte offset within the file at which the defect was detected.
        /// </summary>
        /// <value>A zero-based byte offset into the file being parsed.</value>
        public long Offset { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="DbfFormatException"/> class with the
        /// specified reason, byte offset, and message.
        /// </summary>
        /// <param name="reason">The specific structural defect that was detected.</param>
        /// <param name="offset">The byte offset within the file at which the defect was detected.</param>
        /// <param name="message">A message describing the defect.</param>
        public DbfFormatException(DbfFormatReason reason, long offset, string message)
            : base(message)
        {
            Reason = reason;
            Offset = offset;
        }

        // WR-06: the parameterless, (string), and (string, Exception) constructors were DELETED.
        //
        // They existed only to satisfy the CA1032 "implement standard exception constructors"
        // analyzer, nothing called them, and every one of them handed the caller a FALSE diagnosis:
        // DbfFormatReason has no zero-valued "unspecified" member, so leaving Reason at
        // default(DbfFormatReason) set it to FileTooShortForHeader -- a specific, meaningful, and
        // in every one of those cases WRONG reason.
        //
        //     throw new DbfFormatException("anything at all");
        //     // ex.Reason == DbfFormatReason.FileTooShortForHeader
        //
        // The whole point of Reason (see the enum's own summary) is that a caller can distinguish one
        // defect from another. A constructor that silently fabricates a diagnosis defeats that. This
        // type has exactly one legitimate way to be constructed -- a real reason and a real offset --
        // and now that is the only way it CAN be constructed.
    }
}
