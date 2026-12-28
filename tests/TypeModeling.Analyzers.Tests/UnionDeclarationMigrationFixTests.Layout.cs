using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>宣言の comment と配置と残す member の書き方</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    /// <summary>属性の周りと本体の中の comment の保持</summary>
    /// <param name="before">移行前の宣言</param>
    /// <param name="after">移行後の宣言</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "[Union] // why\npublic partial struct Pet\n{\n    partial void Case(Cat value);\n}",
        " // why\npublic union Pet(Cat);"
    )]
    [Arguments(
        "[Union]\n// why\npublic partial struct Pet\n{\n    partial void Case(Cat value);\n}",
        "\n// why\npublic union Pet(Cat);"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet\n{ // open\n    partial void Case(Cat value);\n}",
        "public union Pet(Cat)\n{ // open\n}"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet\n{\n    partial void Case(Cat value);\n    // close\n}",
        "public union Pet(Cat)\n{\n    // close\n}"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }",
        "public union Pet(Cat, Dog);"
    )]
    public async Task Comments_of_the_declaration_are_kept(string before, string after)
    {
        await VerifyDeclaration(before, after, "");
    }

    /// <summary>書き換えられない利用のある member の本体の終わりへの記述</summary>
    /// <param name="before">移行前の宣言</param>
    /// <param name="after">移行後の宣言</param>
    /// <param name="use">書き換えられない利用</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "[Union]\npublic partial struct Pet\n{\n    partial void Case(int value);\n\n    public int Zero() => 0;\n}",
        "public union Pet(int)\n{\n    public int Zero() => 0;\n\n    public bool HasValue => Value is not null;\n}",
        "static int F(Pet pet) => nameof(pet.HasValue).Length;"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet { partial void Case(int value); }",
        "public union Pet(int) { public bool HasValue => Value is not null;\n}",
        "static int F(Pet pet) => nameof(pet.HasValue).Length;"
    )]
    [Arguments(
        "    [Union]\n    public partial struct Pet { partial void Case(int value); }",
        "    public union Pet(int) { public bool TryGetValue(out int value)\n{\nif (Value is int matched)\n{\nvalue = matched;\nreturn true;\n}\n\nvalue = default;\nreturn false;\n}\n}",
        "static bool F(Pet pet, int _) => pet.TryGetValue(out _);"
    )]
    [Arguments(
        "#nullable disable\n[Union]\npublic partial struct Pet\n{\n    partial void Case(Cat value);\n    partial void Case(int value);\n}",
        "#nullable disable\npublic union Pet(Cat, int)\n{\n    public bool TryGetValue(out Cat value)\n    {\n        if (Value is Cat matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default;\n        return false;\n    }\n}",
        "static void F(Pet pet) { pet.TryGetValue(out Cat? _); }"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet<T>\n{\n    partial void Case(T value);\n}",
        "public union Pet<T>(T)\n{\n    public bool TryGetValue(out T value)\n    {\n        if (Value is T matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default!;\n        return false;\n    }\n}",
        "static void F(Pet<int> pet) { pet.TryGetValue(out int _); }"
    )]
    [Arguments(
        "#nullable disable\n[Union]\npublic partial struct Pet<T>\n{\n    partial void Case(T value);\n}",
        "#nullable disable\npublic union Pet<T>(T)\n{\n    public bool TryGetValue(out T value)\n    {\n        if (Value is T matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default;\n        return false;\n    }\n}",
        "static void F(Pet<int> pet) { pet.TryGetValue(out int _); }"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet\n{\n    partial void Case(int value);\n}",
        "public union Pet(int)\n{\n    public bool TryGetValue(out int value)\n    {\n        if (Value is int matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default;\n        return false;\n    }\n}",
        "static bool F(Pet pet, int _) => pet.TryGetValue(out _);"
    )]
    [Arguments(
        "[Union]\npublic partial struct Pet\n{\n    partial void Case(dynamic value);\n    partial void Case(int value);\n}",
        "public union Pet(dynamic, int)\n{\n    public bool TryGetValue(out dynamic? value)\n    {\n        if (Value is object matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default;\n        return false;\n    }\n}",
        "static bool F(Pet pet) => pet.TryGetValue(out dynamic? _);"
    )]
    public async Task Kept_members_are_written_at_the_end_of_the_body(
        string before,
        string after,
        string use
    )
    {
        await VerifyDeclaration(before, after, use);
    }

    /// <summary>型を書かない捨てる引数の利用の case 型への照合への書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Untyped_discard_becomes_a_match_on_the_case_type()
    {
        await VerifyDeclaration(
            "[Union]\npublic partial struct Pet\n{\n    partial void Case(int value);\n}",
            "public union Pet(int);",
            "static bool F(Pet pet) => pet.TryGetValue(out _);",
            "static bool F(Pet pet) => pet is int;"
        );
    }

    /// <summary>照合に書けない利用のある member だけの保持と他の member の利用の書き換え</summary>
    /// <param name="cases">移行前の Case の宣言</param>
    /// <param name="after">移行後の宣言</param>
    /// <param name="use">移行前の利用</param>
    /// <param name="migratedUse">移行後の利用</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "partial void Case(Cat value);\n    partial void Case(int value);",
        "public union Pet(Cat, int)\n{\n    public bool HasValue => Value is not null;\n}",
        "static bool F(Pet pet) => nameof(pet.HasValue).Length > 99 || pet.TryGetValue(out int age) && age > 1;",
        "static bool F(Pet pet) => nameof(pet.HasValue).Length > 99 || pet is int age && age > 1;"
    )]
    [Arguments(
        "partial void Case((int Age, string Name) value);",
        "public union Pet((int Age, string Name))\n{\n    public bool TryGetValue(out (int Age, string Name) value)\n    {\n        if (Value is global::System.ValueTuple<int, string> matched)\n        {\n            value = matched;\n            return true;\n        }\n\n        value = default;\n        return false;\n    }\n}",
        "static bool F(Pet pet) => pet.HasValue && pet.TryGetValue(out (int Age, string Name) named) && named.Age > 1;",
        "static bool F(Pet pet) => pet is not null && pet.TryGetValue(out (int Age, string Name) named) && named.Age > 1;"
    )]
    public async Task Only_the_member_with_an_unwritable_read_is_kept(
        string cases,
        string after,
        string use,
        string migratedUse
    )
    {
        await VerifyDeclaration(
            "[Union]\npublic partial struct Pet\n{\n    " + cases + "\n}",
            after,
            use,
            migratedUse
        );
    }

    /// <summary>nullable の注釈の無い文書の利用への注釈の無い型の記述</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Match_in_a_document_without_annotations_has_none()
    {
        await VerifyDeclaration(
            "[Union]\npublic partial struct Pet\n{\n    partial void Case(System.Collections.Generic.List<string?> value);\n    partial void Case(int value);\n}",
            "public union Pet(System.Collections.Generic.List<string?>, int);",
            "\n#nullable disable\nstatic bool F(Pet pet) => pet.TryGetValue(out System.Collections.Generic.List<string> _);",
            "\n#nullable disable\nstatic bool F(Pet pet) => pet is System.Collections.Generic.List<string>;"
        );
    }

    /// <summary>宣言と利用の書き換えの結果と error の無さの照合</summary>
    /// <param name="before">移行前の宣言</param>
    /// <param name="after">移行後の宣言</param>
    /// <param name="use">利用を持つ member</param>
    /// <param name="migratedUse">移行後の利用
    /// 変わらないときの null</param>
    /// <returns>照合の完了</returns>
    private static async Task VerifyDeclaration(
        string before,
        string after,
        string use,
        string? migratedUse = null
    )
    {
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(
            workspace.CurrentSolution,
            [Cases, Declared(before), UseMember(use)]
        );
        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .IsEqualTo(Declared(after));
        await Assert
            .That((await migrated.GetDocument(ids[2])!.GetTextAsync()).ToString())
            .IsEqualTo(UseMember(migratedUse ?? use));
        await Assert.That(await Problems(migrated)).IsEmpty();
    }

    private static string Declared(string declaration) =>
        "using System.Runtime.CompilerServices;\n\nnamespace Probe;\n\n" + declaration + "\n";

    private static string UseMember(string member) =>
        "namespace Probe;\n\npublic static class Use\n{\n    " + member + "\n}\n";
}
