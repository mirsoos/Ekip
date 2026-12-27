namespace Ekip.Application.Contracts;

public readonly record struct PatchField<T>
{
    private readonly T _value;
    public bool IsSpecified { get; }
    public T Value => IsSpecified ? _value : throw new InvalidOperationException("Field omitted.");
    private PatchField(T value) => (IsSpecified, _value) = (true, value);
    public static PatchField<T> Set(T value) => new(value);
    public T ValueOr(T current) => IsSpecified ? _value : current;
}
