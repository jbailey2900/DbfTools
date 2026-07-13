using System;

// sample.dbf's 10th column ("ASD") is a DBF Memo field (field-type byte 0x4D / 'M'),
// a block-pointer into a companion .DBT file. Neither DbfReader.cs nor DtDbfReader.cs
// has a case (or a default arm) for 'M' in their field-type switch, so this column is
// never mapped regardless of what CLR type a property declares for it - adding one
// would be a new DBF parsing feature, out of scope for this hardening-only milestone.
// No .DBT file exists for sample.dbf (and never will - it would be real POS data), so
// the memo pointer is untestable anyway. The property is intentionally omitted.
public class Sample
{
    public int CUST_NO { get; set; }
    public string NAME { get; set; }
    public string STREET { get; set; }
    public string CITY { get; set; }
    public string STATE_PROV { get; set; }
    public string ZIP_PST_CD { get; set; }
    public string COUNTRY { get; set; }
    public string PHONE { get; set; }
    public DateTime FRST_CNTCT { get; set; }
}
