using Jamiras.Components;
using System;
using System.Text;

namespace RATools.Data
{
    /// <summary>
    /// Defines a <see cref="Requirement"/> field.
    /// </summary>
    public struct Field
    {
        /// <summary>
        /// Gets or sets the field type.
        /// </summary>
        public FieldType Type { get; set; }

        /// <summary>
        /// Gets or sets the field size.
        /// </summary>
        public FieldSize Size { get; set; }

        /// <summary>
        /// Gets or sets the field value.
        /// </summary>
        /// <remarks>
        /// For <see cref="FieldType.MemoryAddress"/> or <see cref="FieldType.PreviousValue"/> fields, this is the memory address.
        /// For <see cref="FieldType.Value"/> fields, this is a raw value.
        /// For <see cref="FieldType.Recall"/> fields, this is the index of the Remember being referenced.
        /// </remarks>
        public uint Value { get; set; }

        /// <summary>
        /// Gets or sets the field value for floating-point fields.
        /// </summary>
        /// <remarks>
        /// Only used for <see cref="FieldType.Value"/> fields.
        /// </remarks>
        public float Float { get; set; }

        /// <summary>
        /// Returns a <see cref="System.String" /> that represents this instance.
        /// </summary>
        public override string ToString()
        {
            var builder = new StringBuilder();
            AppendString(builder, NumberFormat.Decimal);
            return builder.ToString();
        }

        private static void AppendHexValue(StringBuilder builder, uint value, FieldSize size)
        {
            builder.Append("0x");
            switch (size)
            {
                case FieldSize.Bit0:
                case FieldSize.Bit1:
                case FieldSize.Bit2:
                case FieldSize.Bit3:
                case FieldSize.Bit4:
                case FieldSize.Bit5:
                case FieldSize.Bit6:
                case FieldSize.Bit7:
                    builder.Append(value);
                    break;

                case FieldSize.LowNibble:
                case FieldSize.HighNibble:
                    builder.AppendFormat("{0:X1}", value);
                    break;

                default:
                case FieldSize.Byte:
                case FieldSize.BitCount:
                    builder.AppendFormat("{0:X2}", value);
                    break;

                case FieldSize.Word:
                case FieldSize.BigEndianWord:
                    builder.AppendFormat("{0:X4}", value);
                    break;

                case FieldSize.TByte:
                case FieldSize.BigEndianTByte:
                    builder.AppendFormat("{0:X6}", value);
                    break;

                case FieldSize.DWord:
                case FieldSize.BigEndianDWord:
                    builder.AppendFormat("{0:X8}", value);
                    break;
            }
        }

        /// <summary>
        /// Appends the textual representation of this expression to <paramref name="builder"/>.
        /// </summary>
        internal void AppendString(StringBuilder builder, NumberFormat numberFormat, string addAddress = null)
        {
            switch (Type)
            {
                case FieldType.MemoryAddress:
                    AppendMemoryReference(builder, Value, Size, addAddress);
                    break;

                case FieldType.Value:
                    if (numberFormat == NumberFormat.Decimal)
                        builder.Append(Value);
                    else
                        AppendHexValue(builder, Value, Size);
                    break;

                case FieldType.Float:
                    builder.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0#####}", Float);
                    break;

                case FieldType.PreviousValue:
                    builder.Append("prev(");
                    AppendMemoryReference(builder, Value, Size, addAddress);
                    builder.Append(')');
                    break;

                case FieldType.PriorValue:
                    builder.Append("prior(");
                    AppendMemoryReference(builder, Value, Size, addAddress);
                    builder.Append(')');
                    break;

                case FieldType.BinaryCodedDecimal:
                    builder.Append("bcd(");
                    AppendMemoryReference(builder, Value, Size, addAddress);
                    builder.Append(')');
                    break;

                case FieldType.Invert:
                    builder.Append('~');
                    AppendMemoryReference(builder, Value, Size, addAddress);
                    break;

                case FieldType.Recall:
                    builder.Append("{recall} (@");
                    // Value stores the 1-based index of the Remembered condition.
                    // Display the 0-based index as the expanded list will index starting at 0.
                    // Also note, that the index is not updated if conditions get rearranged.
                    // This just represents a unique identifier for which value is Remembered to prevent equality when everything but the target Remember is the same.
                    builder.Append((int)Value - 1);
                    builder.Append(')');
                    break;

                case FieldType.None:
                    builder.Append("none");
                    break;

                default:
                    throw new NotImplementedException("Unknown FieldType:" + Type);
            }
        }

        /// <summary>
        /// Gets a string representing the function call to reference the specified memory.
        /// </summary>
        public static string GetMemoryReference(uint address, FieldSize size)
        {
            var builder = new StringBuilder();
            AppendMemoryReference(builder, address, size);
            return builder.ToString();
        }

        private static void AppendMemoryReference(StringBuilder builder, uint address, FieldSize size, string addAddress = null)
        {
            builder.Append(size.GetSizeFunction());
            builder.Append('(');

            if (!string.IsNullOrEmpty(addAddress))
            {
                if (address == 0)
                {
                    if (addAddress[0] == '(' && addAddress.EndsWith(") + "))
                        builder.Append(addAddress, 1, addAddress.Length - 5);
                    else
                        builder.Append(addAddress, 0, addAddress.Length - 3);

                    builder.Append(')');
                    return;
                }

                if (addAddress.Contains(" & 0x"))
                {
                    builder.Append('(');
                    builder.Append(addAddress);
                    builder.Length -= 3;
                    builder.Append(") + ");
                }
                else
                {
                    builder.Append(addAddress);
                }
            }

            builder.Append("0x");
            builder.AppendFormat("{0:X6}", address);
            builder.Append(')');
        }

        /// <summary>
        /// Gets the size needed to read the specified number of bytes in little-endian order.
        /// </summary>
        public static FieldSize GetSizeForBytes(int bytes)
        {
            switch (bytes)
            {
                case 1: return FieldSize.Byte;
                case 2: return FieldSize.Word;
                case 3: return FieldSize.TByte;
                case 4: return FieldSize.DWord;
                default: return FieldSize.None;
            }
        }

        /// <summary>
        /// Gets whether or not the field references memory.
        /// </summary>
        public bool IsMemoryReference
        {
            get { return Type.IsMemoryReference(); }
        }

        /// <summary>
        /// Gets whether or not the value of this field is a floating point number.
        /// </summary>
        public bool IsFloat
        {
            get { return Size.IsFloat(); }
        }

        /// <summary>
        /// Appends the serialized field to the <paramref name="builder"/>
        /// </summary>
        /// <remarks>
        /// This is a custom serialization format.
        /// </remarks>
        public void Serialize(StringBuilder builder, SerializationContext serializationContext)
        {
            switch (Type)
            {
                case FieldType.Value:
                    builder.Append(Value);
                    return;

                case FieldType.PreviousValue:
                    builder.Append('d');
                    break;

                case FieldType.PriorValue:
                    builder.Append('p');
                    break;

                case FieldType.BinaryCodedDecimal:
                    builder.Append('b');
                    break;

                case FieldType.Invert:
                    builder.Append('~');
                    break;

                case FieldType.Float:
                    builder.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "f{0:0.0#####}", Float);
                    return;

                case FieldType.Recall:
                    builder.Append("{recall}");
                    return;

                default:
                    break;
            }

            switch (Size)
            {
                case FieldSize.Bit0: builder.Append("0xM"); break;
                case FieldSize.Bit1: builder.Append("0xN"); break;
                case FieldSize.Bit2: builder.Append("0xO"); break;
                case FieldSize.Bit3: builder.Append("0xP"); break;
                case FieldSize.Bit4: builder.Append("0xQ"); break;
                case FieldSize.Bit5: builder.Append("0xR"); break;
                case FieldSize.Bit6: builder.Append("0xS"); break;
                case FieldSize.Bit7: builder.Append("0xT"); break;
                case FieldSize.LowNibble: builder.Append("0xL"); break;
                case FieldSize.HighNibble: builder.Append("0xU"); break;
                case FieldSize.Byte: builder.Append("0xH"); break;
                case FieldSize.Word: builder.Append("0x ");  break;
                case FieldSize.TByte: builder.Append("0xW"); break;
                case FieldSize.DWord: builder.Append("0xX"); break;
                case FieldSize.BitCount: builder.Append("0xK"); break;
                case FieldSize.BigEndianWord: builder.Append("0xI"); break;
                case FieldSize.BigEndianTByte: builder.Append("0xJ"); break;
                case FieldSize.BigEndianDWord: builder.Append("0xG"); break;
                case FieldSize.Float: builder.Append("fF"); break;
                case FieldSize.MBF32: builder.Append("fM"); break;
                case FieldSize.LittleEndianMBF32: builder.Append("fL"); break;
                case FieldSize.BigEndianFloat: builder.Append("fB"); break;
                case FieldSize.Double32: builder.Append("fH"); break;
                case FieldSize.BigEndianDouble32: builder.Append("fI"); break;
            }

            builder.Append(serializationContext.FormatAddress(Value));
        }

        /// <summary>
        /// Creates a <see cref="Field"/> from a serialized value.
        /// </summary>
        /// <param name="tokenizer">The tokenizer.</param>
        public static Field Deserialize(Tokenizer tokenizer)
        {
            var fieldType = FieldType.MemoryAddress;
            switch (tokenizer.NextChar)
            {
                case 'd':
                    fieldType = FieldType.PreviousValue;
                    tokenizer.Advance();
                    break;

                case 'p':
                    fieldType = FieldType.PriorValue;
                    tokenizer.Advance();
                    break;

                case 'b':
                    fieldType = FieldType.BinaryCodedDecimal;
                    tokenizer.Advance();
                    break;

                case '~':
                    fieldType = FieldType.Invert;
                    tokenizer.Advance();
                    break;

                case 'h': // explicit hex value
                    tokenizer.Advance();
                    return new Field { Type = FieldType.Value, Value = ReadHexNumber(tokenizer) };

                case 'v': // explicit decimal value
                    tokenizer.Advance();
                    if (tokenizer.NextChar == '-')
                        goto case '-';
                    return new Field { Type = FieldType.Value, Value = ReadNumber(tokenizer) };

                case '-': // explicit negative decimal value
                    tokenizer.Advance();
                    return new Field { Type = FieldType.Value, Value = (uint)(-(int)ReadNumber(tokenizer)) };

                case '{': // variable
                    tokenizer.Advance();
                    var variable = tokenizer.ReadTo('}');
                    tokenizer.Advance();

                    if (variable == "recall")
                        return new Field { Type = FieldType.Recall, Size = FieldSize.DWord };

                    return new Field();
            }

            if (tokenizer.NextChar == 'f')
            {
                tokenizer.Advance();
                switch (tokenizer.NextChar)
                {
                    case 'F':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.Float, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    case 'B':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.BigEndianFloat, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    case 'M':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.MBF32, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    case 'L':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.LittleEndianMBF32, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    case 'H':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.Double32, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    case 'I':
                        tokenizer.Advance();
                        return new Field { Size = FieldSize.BigEndianDouble32, Type = fieldType, Value = ReadHexNumber(tokenizer) };
                    default: 
                        return new Field { Type = FieldType.Float, Float = ReadFloat(tokenizer) };
                }
            }

            if (!tokenizer.Match("0x"))
                return new Field { Type = FieldType.Value, Value = ReadNumber(tokenizer) };

            FieldSize size = FieldSize.None;
            switch (tokenizer.NextChar)
            {
                case 'm':
                case 'M': size = FieldSize.Bit0; tokenizer.Advance(); break;
                case 'n':
                case 'N': size = FieldSize.Bit1; tokenizer.Advance(); break;
                case 'o':
                case 'O': size = FieldSize.Bit2; tokenizer.Advance(); break;
                case 'p':
                case 'P': size = FieldSize.Bit3; tokenizer.Advance(); break;
                case 'q':
                case 'Q': size = FieldSize.Bit4; tokenizer.Advance(); break;
                case 'r':
                case 'R': size = FieldSize.Bit5; tokenizer.Advance(); break;
                case 's':
                case 'S': size = FieldSize.Bit6; tokenizer.Advance(); break;
                case 't':
                case 'T': size = FieldSize.Bit7; tokenizer.Advance(); break;
                case 'l':
                case 'L': size = FieldSize.LowNibble; tokenizer.Advance(); break;
                case 'u':
                case 'U': size = FieldSize.HighNibble; tokenizer.Advance(); break;
                case 'h':
                case 'H': size = FieldSize.Byte; tokenizer.Advance(); break;
                case 'w':
                case 'W': size = FieldSize.TByte; tokenizer.Advance(); break;
                case 'x':
                case 'X': size = FieldSize.DWord; tokenizer.Advance(); break;
                case 'k':
                case 'K': size = FieldSize.BitCount; tokenizer.Advance(); break;
                case 'i':
                case 'I': size = FieldSize.BigEndianWord; tokenizer.Advance(); break;
                case 'j':
                case 'J': size = FieldSize.BigEndianTByte; tokenizer.Advance(); break;
                case 'g':
                case 'G': size = FieldSize.BigEndianDWord; tokenizer.Advance(); break;
                case '0':
                case '1':
                case '2':
                case '3':
                case '4':
                case '5':
                case '6':
                case '7':
                case '8':
                case '9':
                case 'A':
                case 'a':
                case 'B':
                case 'b':
                case 'C':
                case 'c':
                case 'D':
                case 'd':
                case 'E':
                case 'e':
                case 'F':
                case 'f': size = FieldSize.Word; break;
                case ' ': size = FieldSize.Word; tokenizer.Advance(); break;
            }

            return new Field { Size = size, Type = fieldType, Value = ReadHexNumber(tokenizer) };
        }

        private static uint ReadHexNumber(Tokenizer tokenizer)
        {
            uint value = 0;
            do
            {
                uint charValue;
                switch (tokenizer.NextChar)
                {
                    case '0': charValue = 0; break;
                    case '1': charValue = 1; break;
                    case '2': charValue = 2; break;
                    case '3': charValue = 3; break;
                    case '4': charValue = 4; break;
                    case '5': charValue = 5; break;
                    case '6': charValue = 6; break;
                    case '7': charValue = 7; break;
                    case '8': charValue = 8; break;
                    case '9': charValue = 9; break;
                    case 'a':
                    case 'A': charValue = 10; break;
                    case 'b':
                    case 'B': charValue = 11; break;
                    case 'c':
                    case 'C': charValue = 12; break;
                    case 'd':
                    case 'D': charValue = 13; break;
                    case 'e':
                    case 'E': charValue = 14; break;
                    case 'f':
                    case 'F': charValue = 15; break;
                    default:
                        return value;
                }

                tokenizer.Advance();

                value <<= 4;
                value += charValue;
            } while (true);
        }

        private static uint ReadNumber(Tokenizer tokenizer)
        {
            uint value = 0;
            while (tokenizer.NextChar >= '0' && tokenizer.NextChar <= '9')
            {
                value *= 10;
                value += (uint)(tokenizer.NextChar - '0');
                tokenizer.Advance();
            }

            return value;
        }

        private static float ReadFloat(Tokenizer tokenizer)
        {
            bool isNegative = false;
            if (tokenizer.NextChar == '-')
            {
                tokenizer.Advance();
                isNegative = true;
            }

            var token = tokenizer.ReadNumber();
            var value = float.Parse(token.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            if (isNegative)
                value = -value;

            return value;
        }

        /// <summary>
        /// Creates a copy of the <see cref="Field"/>.
        /// </summary>
        public Field Clone()
        {
            return (Field)MemberwiseClone();
        }

        public Field ChangeType(FieldType newType)
        {
            var newField = Clone();
            newField.Type = newType;
            return newField;
        }

        public Field ChangeSize(FieldSize newSize)
        {
            var newField = Clone();
            newField.Size = newSize;
            return newField;
        }

        /// <summary>
        /// Determines (on a scale from 0 to 100) how similar this field is to another field.
        /// </summary>
        public readonly float GetSimilarity(Field that)
        {
            switch (Type)
            {
                case FieldType.Recall:
                    if (that.Type != FieldType.Recall)
                        return 0.0f;

                    // Recall uses the value field to indicate which Remember is being recalled.
                    // TODO: this should find the actual Remember'ed statement and check that for equality as indices may change
                    return (that.Value == Value) ? 100.0f : 50.0f;

                case FieldType.Value:
                    if (that.Type == FieldType.Value)
                        return that.Value == Value ? 100.0f : 0.0f;
                    if (that.Type == FieldType.Float)
                        return that.Float == Value ? 90.0f : 0.0f;
                    return 0.0f;

                case FieldType.Float:
                    if (that.Type == FieldType.Float)
                        return that.Float == Float ? 100.0f : 0.0f;
                    if (that.Type == FieldType.Value)
                        return that.Value == Float ? 90.0f : 0.0f;
                    return 0.0f;

                default:
                    return ((Value == that.Value) ? 65.0f : 0.0f) +
                           ((Size == that.Size) ? 15.0f : 0.0f) +
                           ((Type == that.Type) ? 20.0f : 0.0f);
            }
        }

        /// <summary>
        /// Determines whether the specified <see cref="System.Object" />, is equal to this instance.
        /// </summary>
        /// <param name="obj">The <see cref="System.Object" /> to compare with this instance.</param>
        /// <returns>
        ///   <c>true</c> if the specified <see cref="System.Object" /> is equal to this instance; otherwise, <c>false</c>.
        /// </returns>
        public override bool Equals(object obj)
        {
            if (!(obj is Field))
                return false;

            var that = (Field)obj;
            return Equals(that);
        }

        private bool Equals(Field that)
        {
            if (that.Type != Type)
                return false;

            switch (Type)
            {
                case FieldType.Value:
                    return (that.Value == Value);

                case FieldType.Float:
                    return (that.Float == Float);

                case FieldType.Recall: // Recall uses the Value field to indicate which Remember is being recalled
                    return (that.Value == Value);

                default:
                    return (that.Value == Value && that.Size == Size);
            }
        }

        /// <summary>
        /// Returns a hash code for this instance.
        /// </summary>
        /// <returns>
        /// A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table. 
        /// </returns>
        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        /// <summary>
        /// Determines if two <see cref="Field"/>s are equivalent.
        /// </summary>
        public static bool operator ==(Field left, Field right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// Determines if two <see cref="Field"/>s are not equivalent.
        /// </summary>
        public static bool operator !=(Field left, Field right)
        {
            return !left.Equals(right);
        }
    }
}
