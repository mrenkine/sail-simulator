using System.Collections.Generic;

namespace SailSim.UI
{
    /// <summary>Decides who speaks and when, so that an order isn't repeated while it is being carried out.</summary>
    public sealed class CrewChat
    {
        private const float OrderSeconds = 1.8f, ReplySeconds = 2.2f;
        private const float SameOrderAfterSeconds = 5f, SameWarningAfterSeconds = 40f;

        private readonly Dictionary<string, float> warnedAt = new();
        private string order = "", reply = "", lastOrder;
        private float lastOrderAt, orderEnds, replyEnds;

        /// <summary>The skipper gives an order and the deckhand answers. Call it for as long as the order is being carried out.</summary>
        public void Order(string orderText, string replyText, float now)
        {
            bool same = orderText == lastOrder && now - lastOrderAt < SameOrderAfterSeconds;
            lastOrder = orderText;
            lastOrderAt = now;
            if (same) return;
            order = orderText;
            reply = replyText;
            orderEnds = now + OrderSeconds;
            replyEnds = orderEnds + ReplySeconds;
        }

        /// <summary>The deckhand says what they see, unless somebody is talking.</summary>
        public void Warn(string text, float now)
        {
            if (now < replyEnds || (warnedAt.TryGetValue(text, out float last) && now - last < SameWarningAfterSeconds)) return;
            warnedAt[text] = now;
            reply = text;
            orderEnds = now;
            replyEnds = now + ReplySeconds;
        }

        public void Silence() => orderEnds = replyEnds = float.NegativeInfinity;

        /// <summary>What is being said, or an empty text.</summary>
        public string Speaking(float now, out bool skipper)
        {
            skipper = now < orderEnds;
            return skipper ? order : now < replyEnds ? reply : "";
        }
    }
}
