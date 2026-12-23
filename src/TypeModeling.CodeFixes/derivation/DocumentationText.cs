using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>文書化の comment の要素の本文の取得</summary>
internal static class DocumentationText
{
    /// <summary>宣言の文書化の comment の要素の本文</summary>
    /// <param name="declaration">宣言</param>
    /// <param name="element">要素の名前</param>
    /// <param name="name">name 属性の値
    /// 属性で選ばないときの null</param>
    /// <returns>行の先頭の /// と前後の空白を除いて行を空白で繋いだ本文
    /// 要素が無いか本文が空のときの null</returns>
    internal static string? Element(SyntaxNode declaration, string element, string? name)
    {
        var found = declaration
            .GetLeadingTrivia()
            .Select(trivia => trivia.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .SelectMany(comment => comment.Content.OfType<XmlElementSyntax>())
            .FirstOrDefault(candidate =>
                candidate.StartTag.Name.LocalName.ValueText == element
                && (
                    name is null
                    || candidate
                        .StartTag.Attributes.OfType<XmlNameAttributeSyntax>()
                        .Any(attribute => attribute.Identifier.Identifier.ValueText == name)
                )
            );
        if (found is null)
            return null;

        var lines = string.Concat(found.Content.Select(content => content.ToFullString()))
            .Split(['\n'], StringSplitOptions.None)
            .Select(line => line.Trim())
            .Select(line =>
                line.StartsWith("///", StringComparison.Ordinal) ? line.Substring(3).Trim() : line
            )
            .Where(line => line.Length > 0);
        var text = string.Join(" ", lines);
        return text.Length == 0 ? null : text;
    }
}
