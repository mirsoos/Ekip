using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.FaceRecognization;

public sealed class FaceVerificationOptionsValidator(IHostEnvironment hostEnvironment)
    : IValidateOptions<FaceVerificationOptions>
{
    public ValidateOptionsResult Validate(string? name, FaceVerificationOptions options)
    {
        var failures = new List<string>();

        if (!Enum.IsDefined(options.Provider))
            failures.Add("FaceVerification:Provider is invalid.");

        if (options.SimilarityThreshold is <= 0.0 or > 1.0)
            failures.Add("FaceVerification:SimilarityThreshold must be in (0, 1].");

        if (options.LivenessThreshold is <= 0.0 or > 1.0)
            failures.Add("FaceVerification:LivenessThreshold must be in (0, 1].");

        if (options.FaceScoreThreshold is <= 0f or > 1f)
            failures.Add("FaceVerification:FaceScoreThreshold must be in (0, 1].");

        if (options.IouThreshold is <= 0f or > 1f)
            failures.Add("FaceVerification:IouThreshold must be in (0, 1].");

        if (options.CooldownSeconds is < 0 or > 86400)
            failures.Add("FaceVerification:CooldownSeconds must be between 0 and 86400.");

        if (options.Provider == FaceVerificationProviderMode.InsightFace)
        {
            var baseDir = Path.IsPathRooted(options.ModelsDirectory)
                ? options.ModelsDirectory
                : Path.Combine(hostEnvironment.ContentRootPath, options.ModelsDirectory);

            var detectorPath = Path.Combine(baseDir, options.DetectorModelFile);
            var recognizerPath = Path.Combine(baseDir, options.RecognizerModelFile);

            if (!File.Exists(detectorPath))
                failures.Add($"Face detector model was not found at '{detectorPath}'.");

            if (!File.Exists(recognizerPath))
                failures.Add($"Face recognizer model was not found at '{recognizerPath}'.");

            if (options.EnableLiveness)
            {
                var livenessPath = Path.Combine(baseDir, options.LivenessModelFile);
                if (!File.Exists(livenessPath))
                    failures.Add($"Face liveness model was not found at '{livenessPath}'.");
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}