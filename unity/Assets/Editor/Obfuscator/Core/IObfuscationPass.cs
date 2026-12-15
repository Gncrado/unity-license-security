namespace SlappyBird.Editor.Obfuscator.Core
{
    public sealed class PassResult
    {
        public string PassId;
        public string DisplayName;
        public int TransformedCount;
        public string Summary;
        public long ElapsedMs;
    }

    public interface IObfuscationPass
    {
        string Id { get; }
        string DisplayName { get; }
        string Description { get; }
        int Order { get; }
        bool IsEnabled(ObfuscationOptions options);
        PassResult Execute(ObfuscationContext context);
    }
}
