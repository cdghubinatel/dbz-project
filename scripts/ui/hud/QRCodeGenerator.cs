using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Gerador de QR Code para as URLs curtas do modo de rede.
///
/// Implementa o modo byte com nível de correção L nas versões 1 a 5
/// (21x21 até 37x37 módulos). Todas essas versões usam um único bloco
/// Reed-Solomon, o que mantém a implementação pequena e cobre URLs de
/// até 108 bytes.
/// </summary>
public static class QRCodeGenerator
{
	// Nível L no formato QR: bits 01.
	private const int EccLevelLFormatBits = 0b01;

	// Usamos a máscara 0; a informação de formato gravada na matriz
	// indica ao leitor qual máscara foi aplicada.
	private const int MaskPattern = 0;

	// Índice = versão. A posição 0 não é usada.
	private static readonly int[] DataCodewordsByVersion = { 0, 19, 34, 55, 80, 108 };
	private static readonly int[] EccCodewordsByVersion = { 0, 7, 10, 15, 20, 26 };

	/// <summary>
	/// Gera uma matriz bool (true = módulo escuro) para o texto informado.
	/// </summary>
	public static bool[,] Generate(string text)
	{
		text ??= string.Empty;
		byte[] payload = Encoding.UTF8.GetBytes(text);

		int version = SelectVersion(payload.Length);

		if (payload.Length > MaxPayloadBytes(version))
		{
			int maxBytes = MaxPayloadBytes(version);
			Console.Error.WriteLine(
				$"QRCodeGenerator: texto com {payload.Length} bytes excede a capacidade " +
				$"da versão {version} ({maxBytes} bytes); truncando."
			);

			Array.Resize(ref payload, maxBytes);
		}

		int size = 17 + version * 4;
		bool[,] modules = new bool[size, size];
		bool[,] isFunction = new bool[size, size];

		DrawFunctionPatterns(modules, isFunction, version);
		DrawCodewords(modules, isFunction, BuildCodewords(payload, version));
		ApplyMask(modules, isFunction);
		DrawFormatBits(modules, isFunction);

		return modules;
	}

	private static int SelectVersion(int payloadBytes)
	{
		for (int version = 1; version < DataCodewordsByVersion.Length; version++)
		{
			if (payloadBytes <= MaxPayloadBytes(version))
				return version;
		}

		return DataCodewordsByVersion.Length - 1;
	}

	private static int MaxPayloadBytes(int version)
	{
		// 4 bits de modo + 8 bits de contagem (versões 1-9) = 12 bits.
		return (DataCodewordsByVersion[version] * 8 - 12) / 8;
	}

	// --- Codificação dos dados ---------------------------------------

	private static byte[] BuildCodewords(byte[] payload, int version)
	{
		int capacityBits = DataCodewordsByVersion[version] * 8;
		var bits = new List<bool>(capacityBits);

		// Indicador de modo byte: 0100.
		AddBits(bits, 0b0100, 4);

		// Contagem de caracteres: 8 bits para as versões 1 a 9.
		AddBits(bits, payload.Length, 8);

		foreach (byte value in payload)
			AddBits(bits, value, 8);

		// Terminador (até 4 bits zero).
		int terminatorBits = Math.Min(4, capacityBits - bits.Count);
		for (int i = 0; i < terminatorBits; i++)
			bits.Add(false);

		// Completa o byte atual.
		while (bits.Count % 8 != 0)
			bits.Add(false);

		int dataBytes = bits.Count / 8;
		byte[] data = new byte[DataCodewordsByVersion[version]];

		for (int i = 0; i < dataBytes; i++)
		{
			int value = 0;

			for (int bit = 0; bit < 8; bit++)
				value = (value << 1) | (bits[i * 8 + bit] ? 1 : 0);

			data[i] = (byte)value;
		}

		// Bytes de preenchimento alternados exigidos pela especificação.
		for (int i = dataBytes, pad = 0; i < data.Length; i++, pad ^= 1)
			data[i] = (byte)(pad == 0 ? 0xEC : 0x11);

		int[] divisor = ComputeDivisor(EccCodewordsByVersion[version]);
		byte[] ecc = ComputeRemainder(data, divisor);

		byte[] codewords = new byte[data.Length + ecc.Length];
		Buffer.BlockCopy(data, 0, codewords, 0, data.Length);
		Buffer.BlockCopy(ecc, 0, codewords, data.Length, ecc.Length);

		return codewords;
	}

	private static void AddBits(List<bool> bits, int value, int count)
	{
		for (int i = count - 1; i >= 0; i--)
			bits.Add(((value >> i) & 1) != 0);
	}

	// --- Reed-Solomon (GF(256), polinômio 0x11D) ---------------------

	private static int[] ComputeDivisor(int degree)
	{
		int[] result = new int[degree];
		result[degree - 1] = 1;

		int root = 1;

		for (int i = 0; i < degree; i++)
		{
			for (int j = 0; j < result.Length; j++)
			{
				result[j] = Multiply(result[j], root);

				if (j + 1 < result.Length)
					result[j] ^= result[j + 1];
			}

			root = Multiply(root, 0x02);
		}

		return result;
	}

	private static byte[] ComputeRemainder(byte[] data, int[] divisor)
	{
		int[] result = new int[divisor.Length];

		foreach (byte value in data)
		{
			int factor = value ^ result[0];
			Array.Copy(result, 1, result, 0, result.Length - 1);
			result[^1] = 0;

			for (int i = 0; i < result.Length; i++)
				result[i] ^= Multiply(divisor[i], factor);
		}

		byte[] remainder = new byte[result.Length];

		for (int i = 0; i < result.Length; i++)
			remainder[i] = (byte)result[i];

		return remainder;
	}

	private static int Multiply(int x, int y)
	{
		int result = 0;

		for (int i = 7; i >= 0; i--)
		{
			result = (result << 1) ^ ((result >> 7) * 0x11D);
			result ^= ((y >> i) & 1) * x;
		}

		return result;
	}

	// --- Desenho da matriz -------------------------------------------

	private static void DrawFunctionPatterns(bool[,] modules, bool[,] isFunction, int version)
	{
		int size = modules.GetLength(0);

		// Padrões de tempo (linha e coluna 6).
		for (int i = 0; i < size; i++)
		{
			SetFunctionModule(modules, isFunction, i, 6, i % 2 == 0);
			SetFunctionModule(modules, isFunction, 6, i, i % 2 == 0);
		}

		// Padrões de posicionamento nos três cantos.
		DrawFinderPattern(modules, isFunction, 3, 3);
		DrawFinderPattern(modules, isFunction, size - 4, 3);
		DrawFinderPattern(modules, isFunction, 3, size - 4);

		// Padrão de alinhamento (versões 2 a 5 têm apenas o canto inferior direito).
		if (version >= 2)
			DrawAlignmentPattern(modules, isFunction, size - 7, size - 7);

		DrawFormatBits(modules, isFunction);
	}

	private static void DrawFinderPattern(
		bool[,] modules,
		bool[,] isFunction,
		int centerColumn,
		int centerRow
	)
	{
		int size = modules.GetLength(0);

		for (int dy = -4; dy <= 4; dy++)
		{
			for (int dx = -4; dx <= 4; dx++)
			{
				int column = centerColumn + dx;
				int row = centerRow + dy;

				if (column < 0 || column >= size || row < 0 || row >= size)
					continue;

				int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
				bool dark = distance != 2 && distance != 4;

				SetFunctionModule(modules, isFunction, row, column, dark);
			}
		}
	}

	private static void DrawAlignmentPattern(
		bool[,] modules,
		bool[,] isFunction,
		int centerColumn,
		int centerRow
	)
	{
		for (int dy = -2; dy <= 2; dy++)
		{
			for (int dx = -2; dx <= 2; dx++)
			{
				int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
				bool dark = distance != 1;

				SetFunctionModule(
					modules,
					isFunction,
					centerRow + dy,
					centerColumn + dx,
					dark
				);
			}
		}
	}

	private static void DrawFormatBits(bool[,] modules, bool[,] isFunction)
	{
		int size = modules.GetLength(0);
		int data = (EccLevelLFormatBits << 3) | MaskPattern;
		int remainder = data;

		for (int i = 0; i < 10; i++)
			remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);

		int bits = ((data << 10) | remainder) ^ 0x5412;

		// Primeira cópia, ao redor do padrão de posicionamento superior esquerdo.
		for (int i = 0; i <= 5; i++)
			SetFunctionModule(modules, isFunction, i, 8, GetBit(bits, i));

		SetFunctionModule(modules, isFunction, 7, 8, GetBit(bits, 6));
		SetFunctionModule(modules, isFunction, 8, 8, GetBit(bits, 7));
		SetFunctionModule(modules, isFunction, 8, 7, GetBit(bits, 8));

		for (int i = 9; i < 15; i++)
			SetFunctionModule(modules, isFunction, 8, 14 - i, GetBit(bits, i));

		// Segunda cópia, dividida entre o canto inferior esquerdo e o superior direito.
		for (int i = 0; i < 8; i++)
			SetFunctionModule(modules, isFunction, 8, size - 1 - i, GetBit(bits, i));

		for (int i = 8; i < 15; i++)
			SetFunctionModule(modules, isFunction, size - 15 + i, 8, GetBit(bits, i));

		// Módulo escuro fixo.
		SetFunctionModule(modules, isFunction, size - 8, 8, true);
	}

	private static void DrawCodewords(bool[,] modules, bool[,] isFunction, byte[] codewords)
	{
		int size = modules.GetLength(0);
		int bitIndex = 0;
		int totalBits = codewords.Length * 8;

		for (int right = size - 1; right >= 1; right -= 2)
		{
			// A coluna 6 é reservada ao padrão de tempo.
			if (right == 6)
				right = 5;

			for (int vertical = 0; vertical < size; vertical++)
			{
				for (int offset = 0; offset < 2; offset++)
				{
					int column = right - offset;
					bool upward = ((right + 1) & 2) == 0;
					int row = upward ? size - 1 - vertical : vertical;

					if (isFunction[row, column] || bitIndex >= totalBits)
						continue;

					bool dark =
						((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;

					modules[row, column] = dark;
					bitIndex++;
				}
			}
		}
	}

	private static void ApplyMask(bool[,] modules, bool[,] isFunction)
	{
		int size = modules.GetLength(0);

		for (int row = 0; row < size; row++)
		{
			for (int column = 0; column < size; column++)
			{
				// Máscara 0: inverte os módulos onde (linha + coluna) é par.
				if (!isFunction[row, column] && (row + column) % 2 == 0)
					modules[row, column] = !modules[row, column];
			}
		}
	}

	private static void SetFunctionModule(
		bool[,] modules,
		bool[,] isFunction,
		int row,
		int column,
		bool dark
	)
	{
		modules[row, column] = dark;
		isFunction[row, column] = true;
	}

	private static bool GetBit(int value, int index)
	{
		return ((value >> index) & 1) != 0;
	}
}
