using System.Text;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Helpers;

public static class EmbeddingTextBuilder
{
    public static string BuildEkipDocument(AiEkipEmbeddingSourceDto ekip)
    {
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(ekip.Title))
        {
            sb.Append("Title: ");
            sb.AppendLine(ekip.Title.Trim());
        }

        sb.Append("Category: ");
        sb.Append(ekip.Category);
        if (!string.IsNullOrWhiteSpace(ekip.SubCategory))
        {
            sb.Append(" / ");
            sb.Append(ekip.SubCategory.Trim());
        }
        sb.AppendLine();

        if (ekip.Tags.Count > 0)
        {
            var validTags = ekip.Tags.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList();
            if (validTags.Count > 0)
            {
                sb.Append("Tags: ");
                sb.AppendLine(string.Join(", ", validTags));
            }
        }

        if (!string.IsNullOrWhiteSpace(ekip.Description))
        {
            sb.Append("Description: ");
            sb.Append(ekip.Description.Trim());
        }

        return sb.ToString().Trim();
    }

    public static string BuildUserIdentityDocument(
        string? bio,
        IReadOnlyList<string> interests,
        string? personaSummary)
    {
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(bio))
        {
            sb.Append("Bio: ");
            sb.AppendLine(bio.Trim());
        }

        if (interests.Count > 0)
        {
            var validInterests = interests.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).ToList();
            if (validInterests.Count > 0)
            {
                sb.Append("Interests: ");
                sb.AppendLine(string.Join(", ", validInterests));
            }
        }

        if (!string.IsNullOrWhiteSpace(personaSummary))
        {
            sb.Append("Social preferences: ");
            sb.Append(personaSummary.Trim());
        }

        return sb.ToString().Trim();
    }
}