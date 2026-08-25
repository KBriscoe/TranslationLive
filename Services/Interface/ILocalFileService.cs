using System.Text.Json.Nodes;

public interface ILocalFileService
{
    public static async Task<JsonObject> LoadJsonAsync(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"The file '{filePath}' was not found.");

        string jsonString = await File.ReadAllTextAsync(filePath);
        if (string.IsNullOrWhiteSpace(jsonString))
            throw new InvalidDataException("The file is empty or contains only whitespace.");
        JsonNode? jsonNode = JsonNode.Parse(jsonString)?.AsObject();
        if (jsonNode is JsonObject jsonObject)
            return jsonObject;
        else
            throw new InvalidDataException("The file does not contain a valid JSON object.");
    }
}