using TranslationLive.Models;

namespace TranslationLive.Services.Interface
{
    public interface ITranslationService
    {
        Task<string> TranslateAsync(string text, Language targetLanguage);
    }
}
