using Azure.AI.OpenAI;
using OpenAI;
using OpenAI.Chat;
using RagWithAzure.Api.Models;
using System.Text.RegularExpressions;

namespace RagWithAzure.Api;

public class RagService
{
    private readonly OpenAIClient _openAiClient;
    private readonly string _deploymentName;
    private readonly string _blogPostsDirectory;
    private readonly ILogger<RagService> _logger;

    public RagService(
        AzureOpenAIClient openAiClient,
        IConfiguration configuration,
        ILogger<RagService> logger)
    {
        _openAiClient = openAiClient;
        _deploymentName = configuration["AzureOpenAI:DeploymentName"] ?? throw new ArgumentNullException("AzureOpenAI:DeploymentName");
        _blogPostsDirectory = configuration["BlogPostsDirectory"] ?? throw new ArgumentNullException("BlogPostsDirectory");
        _logger = logger;
    }

    public async Task<string> AskAsync(string userMessage)
    {
        var relevantDocuments = await FindRelevantDocumentsAsync(userMessage);
        var chatClient = _openAiClient.GetChatClient(_deploymentName);
        var messages = new List<ChatMessage>
        {
            ChatMessage.CreateSystemMessage("You are a helpful assistant that answers questions based on my content.")
        };

        var context = string.Join("\n\n", relevantDocuments.Select(x => $"Title: {x.Title} / Content: {x.Content}"));
        messages.Add(ChatMessage.CreateSystemMessage($"Context for this question:\n{context}"));
        messages.Add(ChatMessage.CreateUserMessage(userMessage));
        
        var chatCompletions = await chatClient.CompleteChatAsync(messages.ToArray());
        return string.Join(", ", chatCompletions.Value.Content.Select(c => c.Text));
    }
    
    private async Task<List<Item>> FindRelevantDocumentsAsync(string userMessage)
    {
        try
        {
            var relevantDocuments = new List<Item>();
            var directory = new DirectoryInfo(_blogPostsDirectory);
            
            if (!directory.Exists)
            {
                _logger.LogWarning("Blog posts directory {Directory} does not exist", _blogPostsDirectory);
                return relevantDocuments;
            }

            var blogPostDirs = directory.GetDirectories("*", SearchOption.AllDirectories);
            var searchTerms = userMessage.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var blogPostDir in blogPostDirs)
            {
                var indexFile = Path.Combine(blogPostDir.FullName, "index.md");
                if (!File.Exists(indexFile)) continue;

                var content = await File.ReadAllTextAsync(indexFile);
                var contentLower = content.ToLower();
                
                var titleMatch = Regex.Match(content, @"title:\s*(.+?)(?:\n|$)", RegexOptions.Multiline);
                var title = titleMatch.Success ? titleMatch.Groups[1].Value.Trim() : blogPostDir.Name;

                var descriptionMatch = Regex.Match(content, @"description:\s*(.+?)(?:\n|$)", RegexOptions.Multiline);
                var description = descriptionMatch.Success ? descriptionMatch.Groups[1].Value.Trim() : string.Empty;

                var matchCount = searchTerms.Count(term => 
                    contentLower.Contains(term) || 
                    (description != string.Empty && description.ToLower().Contains(term)));

                if (matchCount > 0)
                {
                    relevantDocuments.Add(new Item
                    {
                        Title = title,
                        Content = content,
                        Score = matchCount
                    });
                }
            }

            return relevantDocuments.OrderByDescending(d => d.Score).Take(3).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding relevant documents");
            return new List<Item>();
        }
    }
}