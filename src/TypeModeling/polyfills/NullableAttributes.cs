#if NETSTANDARD2_0
namespace System.Diagnostics.CodeAnalysis;

/// <summary>戻り値が指定の値のとき out の引数が null でないことの注記</summary>
/// <param name="returnValue">out の引数が null でないときの戻り値</param>
[AttributeUsage(AttributeTargets.Parameter)]
internal sealed class NotNullWhenAttribute(bool returnValue) : Attribute
{
    /// <summary>out の引数が null でないときの戻り値</summary>
    public bool ReturnValue { get; } = returnValue;
}

/// <summary>戻り値が指定の値のとき out の引数が既定値でありうることの注記</summary>
/// <param name="returnValue">out の引数が既定値でありうるときの戻り値</param>
[AttributeUsage(AttributeTargets.Parameter)]
internal sealed class MaybeNullWhenAttribute(bool returnValue) : Attribute
{
    /// <summary>out の引数が既定値でありうるときの戻り値</summary>
    public bool ReturnValue { get; } = returnValue;
}

/// <summary>型が null を許しても値が null にならないことの注記</summary>
[AttributeUsage(
    AttributeTargets.Field
        | AttributeTargets.Parameter
        | AttributeTargets.Property
        | AttributeTargets.ReturnValue
)]
internal sealed class NotNullAttribute : Attribute;

/// <summary>型が null を許さなくても値が既定値でありうることの注記</summary>
[AttributeUsage(
    AttributeTargets.Field
        | AttributeTargets.Parameter
        | AttributeTargets.Property
        | AttributeTargets.ReturnValue
)]
internal sealed class MaybeNullAttribute : Attribute;

/// <summary>引数が null でなければ戻り値も null でないことの注記</summary>
/// <param name="parameterName">null でないことが戻り値に伝わる引数の名前</param>
[AttributeUsage(
    AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue,
    AllowMultiple = true
)]
internal sealed class NotNullIfNotNullAttribute(string parameterName) : Attribute
{
    /// <summary>null でないことが戻り値に伝わる引数の名前</summary>
    public string ParameterName { get; } = parameterName;
}

/// <summary>呼び出しから戻らないことの注記</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class DoesNotReturnAttribute : Attribute;
#endif
