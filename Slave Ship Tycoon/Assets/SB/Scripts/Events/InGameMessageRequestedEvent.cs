namespace SB.Core.EventBus
{
    public readonly struct InGameMessageRequestedEvent : IEvent
    {
        public readonly string Message;
        public InGameMessageRequestedEvent(string message) => Message = message;
    }
}
