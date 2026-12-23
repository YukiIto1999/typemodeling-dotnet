using System.Reflection;

namespace TypeModeling.Specification;

/// <summary>テストの assembly が受け持つ種類の検査を持つ能力を全て名指すことの照合</summary>
public static class VerificationCoverage
{
    /// <summary>
    /// 種類 kind の検査を持つ能力ごとの tests のどれかのテストの <see cref="VerifiesAttribute"/> での名指しの照合
    /// key: 「verifies:{kind}:{能力の ID}」
    /// 名指しの置き場: テストの class か public の method
    /// </summary>
    /// <param name="tests">テストの assembly</param>
    /// <param name="kind">その assembly が受け持つ検査の種類</param>
    /// <returns>台帳との食い違いと名指しの誤り(能力でない field・種類 kind を持たない能力)</returns>
    public static IReadOnlyList<string> Reconcile(Assembly tests, Verification kind)
    {
        var capabilities = Catalog.Current.Capabilities.ToDictionary(
            entry => (entry.Holder, entry.Field),
            entry => entry.Value
        );
        var named = tests
            .GetTypes()
            .SelectMany(type =>
                type.GetMethods(
                        BindingFlags.Public
                            | BindingFlags.Instance
                            | BindingFlags.Static
                            | BindingFlags.DeclaredOnly
                    )
                    .Prepend<MemberInfo>(type)
            )
            .SelectMany(member =>
                member
                    .GetCustomAttributes<VerifiesAttribute>()
                    .Select(verifies => (Member: member, Verifies: verifies))
            )
            .ToArray();
        var misnamed = named
            .Select(pair =>
                Misnaming(
                    pair.Member,
                    pair.Verifies,
                    capabilities.GetValueOrDefault(
                        (pair.Verifies.Holder.Name, pair.Verifies.Field)
                    ),
                    kind
                )
            )
            .OfType<string>();
        var verified = named
            .Select(pair =>
                capabilities.GetValueOrDefault((pair.Verifies.Holder.Name, pair.Verifies.Field))
            )
            .OfType<Capability>()
            .Select(capability => capability.Id)
            .ToHashSet(StringComparer.Ordinal);
        var scope = $"verifies:{kind}:";
        var keys = capabilities
            .Values.Where(capability => capability.Verifications.Contains(kind))
            .ToDictionary(capability => scope + capability.Id, capability => capability.Id);
        var outcome = new CheckOutcome(
            keys.Keys,
            keys.Where(key => !verified.Contains(key.Value))
                .ToDictionary(key => key.Key, _ => "どのテストも名指さない")
        );
        return [.. misnamed.Concat(Pending.Reconcile(scope, outcome))];
    }

    private static string? Misnaming(
        MemberInfo member,
        VerifiesAttribute verifies,
        Capability? capability,
        Verification kind
    )
    {
        var where = member is Type type
            ? type.FullName
            : $"{member.DeclaringType?.FullName}.{member.Name}";
        return capability switch
        {
            null => $"{where}: {verifies.Holder.Name}.{verifies.Field} は仕様の能力でない",
            _ when !capability.Verifications.Contains(kind) =>
                $"{where}: 能力 {capability.Id} の検査の種類に {kind} が無い。仕様に足すか名指しを外す",
            _ => null,
        };
    }
}
