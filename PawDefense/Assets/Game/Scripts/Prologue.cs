namespace PawDefense
{
    public enum StoryBeat
    {
        Map, Village, Granny, Mail, Alarm, Prints, Hungry, Granary,
        Haystack, Biscuit, Share, Question, Cave, HungryDays, EmptyBell, Mill, Canal, Repair, Promise,
        Ring, Alien, Wheat, Friends, Where, Left, Together, Gate,
        Hay, Ears, Joined, NewDoor, Scarf, Letters, Goodbye, Postcard, Atlas
    }

    public static class Prologue
    {
        public static StoryBeat Chapter(StoryBeat beat) => beat < StoryBeat.Haystack ? StoryBeat.Map :
            beat < StoryBeat.Ring ? StoryBeat.Haystack : beat < StoryBeat.Hay ? StoryBeat.Ring : StoryBeat.Hay;

        // Skips stop at a battle, the promise, or the next chapter. Only settlement can cross a battle.
        public static StoryBeat Next(StoryBeat beat, bool skip)
        {
            if (beat == StoryBeat.Granary || beat == StoryBeat.Gate || beat == StoryBeat.Atlas)
                throw new System.InvalidOperationException();
            if (!skip) return beat + 1;
            if (beat < StoryBeat.Granary) return StoryBeat.Granary;
            if (beat < StoryBeat.Promise) return StoryBeat.Promise;
            if (beat == StoryBeat.Promise) return StoryBeat.Ring;
            if (beat < StoryBeat.Gate) return StoryBeat.Gate;
            return StoryBeat.Atlas;
        }
    }
}
