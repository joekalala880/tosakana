# Draft: question to the author of F5-TTS-OpenBible-Lingala
(To post on https://huggingface.co/multilingual-tts/F5-TTS-OpenBible-Lingala/discussions or the open-bible-models GitHub issues. Not sent yet.)

**Title:** Commercial use of F5-TTS-OpenBible-Lingala output in a video game: licensing questions

Hello, and thank you for releasing open Lingala speech models. They are rare and very valuable.

I am developing TOSAKANA, an independent open-world game set in Kinshasa. It will have Lingala dialogue mixed with French. Before using your model I want to make sure we respect its license. Could you help with these questions?

1. **Base weights.** The model card says the model was "trained from scratch", but its metadata lists `base_model: SWivid/F5-TTS`. Was any SWivid pretrained checkpoint (CC-BY-NC, trained on Emilia) used to start training? Or does `base_model` only refer to the architecture?
2. **Training audio.** Which open.bible Lingala audio edition did you use, and under which license is it published? We understand it as CC BY-SA 4.0 from Biblica's Open Bible project. Is that right?
3. **Generated speech.** Do you consider speech generated with the model to be covered by CC BY-SA 4.0? If yes, how should it be credited in a game's credits?
4. **Distribution.** Do you see any problem with distributing generated lines inside a paid game on platforms such as Steam or app stores, given CC BY-SA 4.0's clause on technological measures?
5. **Reference voices.** We would only use reference clips from people who signed a consent agreement, never the Open Bible narrators' voices. Does that match your intended use?

We will credit the model and the Open Bible project, and follow Biblica's trademark rules.

Thank you very much,
[your name], TOSAKANA
