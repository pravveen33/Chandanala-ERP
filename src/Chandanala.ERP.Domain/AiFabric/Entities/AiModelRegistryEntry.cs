using Chandanala.ERP.Domain.AiFabric.Enums;
using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.AiFabric.Entities;

public sealed class AiModelRegistryEntry : AuditableEntity
{
    private AiModelRegistryEntry()
    {
    }

    public string ModelId { get; private set; } = string.Empty;

    public string Provider { get; private set; } = string.Empty;

    public AiModelTier Tier { get; private set; }

    public bool SupportsPrefixCache { get; private set; }

    public bool SupportsStructuredJson { get; private set; }

    public decimal InputCostPer1M { get; private set; }

    public decimal CachedInputCostPer1M { get; private set; }

    public decimal OutputCostPer1M { get; private set; }

    public int MaxContextTokens { get; private set; }

    public bool IsEnabled { get; private set; } = true;

    public static AiModelRegistryEntry Create(
        string modelId,
        string provider,
        AiModelTier tier,
        bool supportsPrefixCache,
        bool supportsStructuredJson,
        decimal inputCostPer1M,
        decimal cachedInputCostPer1M,
        decimal outputCostPer1M,
        int maxContextTokens,
        bool isEnabled = true)
    {
        if (string.IsNullOrWhiteSpace(modelId))
            throw new ArgumentException("ModelId is required.", nameof(modelId));

        if (string.IsNullOrWhiteSpace(provider))
            throw new ArgumentException("Provider is required.", nameof(provider));

        if (inputCostPer1M < 0m)
            throw new ArgumentOutOfRangeException(nameof(inputCostPer1M), "InputCostPer1M cannot be negative.");

        if (cachedInputCostPer1M < 0m)
            throw new ArgumentOutOfRangeException(nameof(cachedInputCostPer1M), "CachedInputCostPer1M cannot be negative.");

        if (outputCostPer1M < 0m)
            throw new ArgumentOutOfRangeException(nameof(outputCostPer1M), "OutputCostPer1M cannot be negative.");

        if (maxContextTokens <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxContextTokens), "MaxContextTokens must be greater than zero.");

        return new AiModelRegistryEntry
        {
            ModelId = modelId.Trim(),
            Provider = provider.Trim(),
            Tier = tier,
            SupportsPrefixCache = supportsPrefixCache,
            SupportsStructuredJson = supportsStructuredJson,
            InputCostPer1M = inputCostPer1M,
            CachedInputCostPer1M = cachedInputCostPer1M,
            OutputCostPer1M = outputCostPer1M,
            MaxContextTokens = maxContextTokens,
            IsEnabled = isEnabled
        };
    }
}
