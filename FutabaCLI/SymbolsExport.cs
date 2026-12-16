namespace FutabaCLI;

internal static class SymbolsExport {
	internal static readonly Dictionary<string, Action<string, Assembler>> Lookup = new(StringComparer.OrdinalIgnoreCase) {
		["mesen"] = ExportSymbols_Mlb,
		["mlb"] = ExportSymbols_Mlb,

		["wla"] = ExportSymbols_Wla,

		["reusable"] = ExportSymbols_Reusable,
	};

	private static char GetCharFromNum(int n) {
		n &= 0xF;

		int offset = n < 10 ? '0' : ('A' - 10);

		return (char) (offset + n);
	}

	internal static void ExportSymbols_Reusable(string outputPath, Assembler assembler) {
		FileInfo symfile = new(Path.ChangeExtension(outputPath, ".sym"));

		using var w = new StreamWriter(Helpers.WaitForAndCreateStream(symfile));
		w.BaseStream.Clear();

		var list = assembler.GetSymbols().Values;

		Span<char> symbolValue = stackalloc char[10];
		symbolValue[0] = ' ';
		symbolValue[1] = '=';
		symbolValue[2] = ' ';
		symbolValue[3] = '$';

		Span<char> addrWrite = symbolValue[4..];

		foreach (var s in list) {
			w.WriteLine(s.Name);

			WriteHex6(s.DefaultValue, addrWrite);
			w.Write(symbolValue);
		}
	}

	private static void WriteHex6(int value, Span<char> destination) {
		destination[0] = GetCharFromNum(value >> 20);
		destination[1] = GetCharFromNum(value >> 16);
		destination[2] = GetCharFromNum(value >> 12);
		destination[3] = GetCharFromNum(value >> 8);
		destination[4] = GetCharFromNum(value >> 4);
		destination[5] = GetCharFromNum(value >> 0);
	}

	internal static void ExportSymbols_Wla(string outputPath, Assembler assembler) {
		FileInfo symfile = new(Path.ChangeExtension(outputPath, ".sym"));

		using var w = new StreamWriter(Helpers.WaitForAndCreateStream(symfile));
		w.BaseStream.Clear();

		var list = assembler.GetSymbols().Values;

		w.WriteLine("[labels]");

		Span<char> symaddress = stackalloc char[8];
		symaddress[2] = ':';
		symaddress[7] = ' ';

		foreach (var s in list) {
			int wval = s.DefaultValue;
			symaddress[0] = GetCharFromNum(wval >> 20);
			symaddress[1] = GetCharFromNum(wval >> 16);
			symaddress[3] = GetCharFromNum(wval >> 12);
			symaddress[4] = GetCharFromNum(wval >> 8);
			symaddress[5] = GetCharFromNum(wval >> 4);
			symaddress[6] = GetCharFromNum(wval >> 0);

			w.Write(symaddress);
			w.WriteLine(s.Name);
		}
	}

	internal static void ExportSymbols_Mlb(string outputPath, Assembler assembler) {
		FileInfo symfile = new(Path.ChangeExtension(outputPath, ".mlb"));

		using var w = new StreamWriter(Helpers.WaitForAndCreateStream(symfile));
		w.BaseStream.Clear();

		var list = assembler.GetSymbols().Values;

		// set up some stack space for hex conversion
		Span<char> addrHex = stackalloc char[13];

		Span<char> addrHexShort = addrHex.Slice(0, 6);

		addrHex[6] = '-';

		foreach (var s in list) {
			int size;
			int addr;

			switch (s) {
				case Label or AssignedSymbol:
					size = 1;
					addr = s.DefaultValue;
					break;

				case AllocatedSymbol a:
					size = a.Size;
					addr = s.DefaultValue;
					break;

				case Buoy:
					size = 1;
					addr = s.Address;
					break;

				default:
					continue;
			}

			int writeOffset;

			if (assembler.AddressIsRom(addr)) {
				if (assembler.Coprocessor is Coprocessor.SA1 && AddressIsBwram(addr, out writeOffset)) {
					w.Write("SnesSaveRam:");
				} else {
					w.Write("SnesPrgRom:");
					writeOffset = s.BinaryOffset;
				}

			} else if (AddressIsWram(addr, out writeOffset)) {
				w.Write("SnesWorkRam:");

			} else if (assembler.Coprocessor is Coprocessor.SA1 && AddressIsIram(addr, out writeOffset)) {
				w.Write("Sa1InternalRam:");

			} else {
				w.Write("SnesMemory:");
				writeOffset = s.DefaultValue;
			}

			Helpers.WriteHexAddress(writeOffset, addrHex, 0);

			if (size < 2) {
				w.Write(addrHexShort);
			} else {
				Helpers.WriteHexAddress(writeOffset + size - 1, addrHex, 7);
				w.Write(addrHex);
			}

			w.Write(':');
			w.WriteLine(s.Name);
		}
	}

	static bool AddressIsBwram(int addr, out int offset) {
		if (((uint) addr & 0xFFF0_0000u) is 0x40_0000) {
			offset = addr & 0x0F_FFFF;
			return true;
		}

		offset = 0;
		return false;
	}

	static bool AddressIsWram(int addr, out int offset) {
		// test for WRAM
		// including full int test elides bounds checking
		if (((uint) addr & 0xFFFE_0000u) is 0x7E_0000) {
			offset = addr & 0x1_FFFF;
			return true;
		}

		// limit to mirrored banks
		// ditto re:bounds
		addr &= unchecked((int) 0xFF40_FFFF);

		if ((uint) addr < 0x2000) {
			offset = addr;
			return true;
		}

		offset = 0;
		return false;
	}

	static bool AddressIsIram(int addr, out int offset) {
		// test for WRAM
		// including full int test elides bounds checking
		addr &= unchecked((int) 0xFF40_FFFF);

		if ((uint) addr is >= 0x3000 and < 0x4000) {
			offset = addr & 0x1FFF;
			return true;
		}

		offset = 0;
		return false;
	}
}
