using System;

public partial class NamedIdRegistry
{
    public readonly record struct RefId (NamedIdRegistry Reg, string Key, int Value) {
        public static implicit operator int(RefId id) => id.Value;
        public static implicit operator string(RefId id) => id.Key;
    }
}
