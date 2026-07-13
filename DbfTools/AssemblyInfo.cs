using System.Runtime.CompilerServices;

// The friend list is part of the public surface. This phase's goal is a MINIMAL public surface, and
// the surface is only minimal if the friend list is minimal too.
[assembly: InternalsVisibleTo("DbfToolsTests")]

// Load-bearing: Dbf2ClassGenerator genuinely consumes internals today (DbfFieldReader and
// FieldDescriptor). That it needs a friend-assembly backdoor at all is a signal that the
// schema-analysis API may want to be properly public, with a public DTO -- worth revisiting when the
// package's surface is finalized.
[assembly: InternalsVisibleTo("Dbf2ClassGenerator")]

// WR-12: InternalsVisibleTo("DbfToCsv") was REMOVED. DbfToCsv touches exactly one library API --
// DbfReader.ReadDataTable -- which is public. The grant bought it nothing and widened the surface.
