namespace ApexUI.Core;

public enum KeyboardKind { Text, Integer, Decimal }

/// What an on-screen keyboard should look like for the focused field.
public readonly record struct KeyboardOptions(KeyboardKind Kind = KeyboardKind.Text, bool IsMultiLine = false, bool IsPassword = false);
