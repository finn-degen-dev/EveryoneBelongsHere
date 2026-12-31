using System;
using System.Collections.Generic;
using EveryoneBelongsHere.Core;

namespace EveryoneBelongsHere.Story
{
    [Serializable]
    public class StorySequenceData
    {
        public string id;
        public string sceneId;
        public string roomId;
        public List<StoryStep> steps = new List<StoryStep>();
    }

    /// <summary>
    /// Unified step supporting "dialogue", "intertitle", "title_card", "thought", and "free_roam".
    /// </summary>
    [Serializable]
    public class StoryStep
    {
        public string id;
        public string type = "dialogue"; // dialogue | intertitle | title_card | thought | free_roam

        // Text / presentation
        public string speaker;
        public string portraitId;
        public string text;
        public string subtitle;
        public string chapter;
        public string bgImage;
        public string puzzleId;

        // Timing for intertitle / title_card (0 = wait for click/space)
        public float duration;
        public bool autoAdvance;

        // Audio cues
        public string sfx;
        public string ambience;
        public float ambienceFade = 0.8f;
        public float ambienceVolume;
        public bool stopAmbience;

        // State & flow
        public string condition;
        public string room;
        public string memoryEcho;
        public List<StateEffect> effects = new List<StateEffect>();
        public List<DelayedEvent> queueEvents = new List<DelayedEvent>();
        public List<StoryChoice> choices = new List<StoryChoice>();
        public string nextStepId;
        public string nextSequence;
    }

    [Serializable]
    public class StoryChoice
    {
        public string text;
        public string condition;
        public List<StateEffect> effects = new List<StateEffect>();
        public List<DelayedEvent> queueEvents = new List<DelayedEvent>();
        public string nextStepId;
        public string nextSequence;
    }
}
