using System.Runtime.CompilerServices;

// Grants DbfToolsTests access to Common.GenerateCSharpClass so the generate-then-read round trip --
// the generator's entire reason to exist -- is covered by an executable test rather than assumed
// (CR-04).
[assembly: InternalsVisibleTo("DbfToolsTests")]
