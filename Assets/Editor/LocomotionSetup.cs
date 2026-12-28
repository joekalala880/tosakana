using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// V20: real motion-capture walking for the people (the player, the crowd, the story people).
// Source: Quaternius "Universal Animation Library" 1 and 2 (Standard, CC0 - free for commercial games, no credit needed),
// kept in Assets/ThirdParty/Animations/Quaternius (not in the public repo). The _RM files carry root motion, so Unity knows how
// fast each clip really walks: the blend tree's thresholds are those speeds, and each person's real speed picks the blend, so
// the feet do not slide. MetaHumanMotion plays this controller for standing and walking, and its own poses for the rest.
// Batch: -executeMethod LocomotionSetup.Ensure
public static class LocomotionSetup
{
	public const string Dir = "Assets/ThirdParty/Animations/Quaternius";
	public const string ControllerPath = "Assets/ThirdParty/Animations/Resources/CrowdLocomotion.controller";
	// V20 activities (MetaHumanMotion.Act): what a standing person does. Index = the "Act" parameter (0 = moving / standing).
	public static readonly string[] Acts = { null, "Sitting_Idle_Loop", "Sitting_Talking_Loop", "Consume", "PickUp_Table", "Crouch_Idle_Loop",
		"Idle_Rail_Loop", "Dance_Loop", "Fixing_Kneeling", "Yes", "Idle_No_Loop", "Interact", "Push_Loop", "Driving_Loop" };
	static readonly string[] LoopedActs = { "Consume", "PickUp_Table", "Fixing_Kneeling", "Yes", "Interact" };
	// step 5: the fight states (MetaHumanMotion starts them itself): state name, clip, plays at the "FightSpeed" parameter (or stands still)
	public static readonly string[,] Fights = { { "F_Guard", "Punch_Jab", "still" }, { "F_Jab", "Punch_Jab", "" }, { "F_Cross", "Punch_Cross", "" }, { "F_Hook", "Melee_Hook", "" }, { "F_HookRec", "Melee_Hook_Rec", "" },
		{ "F_HitHead", "Hit_Head", "" }, { "F_HitChest", "Hit_Chest", "" }, { "F_Fall", "Death01", "" }, { "F_Knock", "Hit_Knockback", "" } };
	static readonly string[] Files = { Dir + "/UAL1_Standard_RM.fbx", Dir + "/UAL2_Standard_RM.fbx" };

	[MenuItem("Tools/Tosakana/Build crowd locomotion (mocap)")]
	public static void Ensure()
	{
		foreach (string f in Files)
		{
			ModelImporter mi = AssetImporter.GetAtPath(f) as ModelImporter;
			if (mi == null) { Debug.Log("TOSAKANA-LOCO missing " + f); return; }
			bool changed = mi.animationType != ModelImporterAnimationType.Human;
			mi.animationType = ModelImporterAnimationType.Human;
			mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			mi.importAnimation = true;
			ModelImporterClipAnimation[] clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
			foreach (ModelImporterClipAnimation c in clips)
			{
				bool loop = c.name.Contains("_Loop") || c.name.EndsWith("Idle") || System.Array.IndexOf(LoopedActs, c.name.Substring(c.name.LastIndexOf('|') + 1)) >= 0;
				c.loopTime = loop; c.loopPose = loop;
				c.lockRootRotation = true; c.keepOriginalOrientation = true;    // turning is done by the game
				c.rotationOffset = 180f;                                        // the library's people look the other way (-Z): without this everyone walked backwards
				c.lockRootHeightY = true; c.keepOriginalPositionY = true;        // the height comes from the ground
				c.lockRootPositionXZ = false;                                    // forward motion = root motion (measured, not applied)
			}
			mi.clipAnimations = clips;
			if (changed || true) mi.SaveAndReimport();
		}

		Dictionary<string, AnimationClip> all = new Dictionary<string, AnimationClip>();
		foreach (string f in Files)
			foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(f))
				if (o is AnimationClip c && !c.name.StartsWith("__preview"))
				{
					string n = c.name.Substring(c.name.LastIndexOf('|') + 1);
					if (!all.ContainsKey(n)) all[n] = c;
				}
		AnimationClip Get(string n) { AnimationClip c; if (!all.TryGetValue(n, out c)) Debug.Log("TOSAKANA-LOCO no clip " + n); return c; }
		float Speed(AnimationClip c) { return c == null ? 0f : new Vector2(c.averageSpeed.x, c.averageSpeed.z).magnitude; }

		System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ControllerPath));
		AssetDatabase.DeleteAsset(ControllerPath);
		AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
		ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ac.AddParameter("IdleKind", AnimatorControllerParameterType.Float);
		ac.AddParameter("Carry", AnimatorControllerParameterType.Float);
		ac.AddParameter("Act", AnimatorControllerParameterType.Int);
		ac.AddParameter("Style", AnimatorControllerParameterType.Float);
		ac.AddParameter(new AnimatorControllerParameter { name = "FightSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

		BlendTree root;
		AnimatorState st = ac.CreateBlendTreeInController("Move", out root, 0);
		root.blendType = BlendTreeType.Simple1D; root.blendParameter = "Carry"; root.useAutomaticThresholds = false;

		BlendTree idle = new BlendTree { name = "Idle", blendType = BlendTreeType.Simple1D, blendParameter = "IdleKind", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
		AssetDatabase.AddObjectToAsset(idle, ac);
		idle.AddChild(Get("Idle_Loop"), 0f); idle.AddChild(Get("Idle_Talking_Loop"), 1f); idle.AddChild(Get("Idle_TalkingPhone_Loop"), 2f); idle.AddChild(Get("Idle_FoldArms_Loop"), 3f);

		BlendTree walk = new BlendTree { name = "Walk", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
		AssetDatabase.AddObjectToAsset(walk, ac);
		AnimationClip w = Get("Walk_Loop"), j = Get("Jog_Fwd_Loop"), s = Get("Sprint_Loop");
		AnimationClip wf = Get("Walk_Formal_Loop");
		BlendTree MakeStyle(string n)
		{
			BlendTree b = new BlendTree { name = n, blendType = BlendTreeType.Simple1D, blendParameter = "Style", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
			AssetDatabase.AddObjectToAsset(b, ac);
			b.AddChild(w, 0f); if (wf != null) b.AddChild(wf, 1f);
			return b;
		}
		float sw = Speed(w);
		walk.AddChild(idle, 0f); walk.AddChild(MakeStyle("Walk styles"), sw); walk.AddChild(MakeStyle("Walk styles quick"), sw * 1.8f);
		ChildMotion[] cm = walk.children; cm[2].timeScale = 1.8f; walk.children = cm;   // (a brisk walk: the same steps, faster)
		walk.AddChild(j, Speed(j)); walk.AddChild(s, Speed(s));

		BlendTree carry = new BlendTree { name = "Carry", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
		AssetDatabase.AddObjectToAsset(carry, ac);
		AnimationClip wc = Get("Walk_Carry_Loop");
		carry.AddChild(Get("Idle_Loop"), 0f); carry.AddChild(wc, Speed(wc));

		root.AddChild(walk, 0f); root.AddChild(carry, 1f);
		// the activities: from any state, a short blend (0.35 s) into the one the game asks for, and back to moving
		AnimatorStateMachine sm = ac.layers[0].stateMachine;
		int acts = 0;
		for (int i = 1; i < Acts.Length; i++)
		{
			AnimationClip c = Get(Acts[i]); if (c == null) continue;
			AnimatorState a = sm.AddState(Acts[i]); a.motion = c; acts++;
			AnimatorStateTransition tr = sm.AddAnyStateTransition(a);
			tr.AddCondition(AnimatorConditionMode.Equals, i, "Act"); tr.duration = 0.35f; tr.canTransitionToSelf = false; tr.hasExitTime = false;
		}
		AnimatorStateTransition back = sm.AddAnyStateTransition(st);
		back.AddCondition(AnimatorConditionMode.Equals, 0, "Act"); back.duration = 0.35f; back.canTransitionToSelf = false; back.hasExitTime = false;
		Debug.Log("TOSAKANA-LOCO activities " + acts + " of " + (Acts.Length - 1) + ", formal walk " + (wf != null ? Speed(wf).ToString("0.00") : "missing"));
		// the fight moves: no transitions in, the script fades to them; "Act" = 50 while one plays, so "back" (Act = 0) ends it
		int fights = 0;
		for (int i = 0; i < Fights.GetLength(0); i++)
		{
			AnimationClip c = Get(Fights[i, 1]); if (c == null) continue;
			AnimatorState a = sm.AddState(Fights[i, 0]); a.motion = c; fights++;
			if (Fights[i, 2] == "still") a.speed = 0f; else { a.speedParameterActive = true; a.speedParameter = "FightSpeed"; }
		}
		// fists up while walking at someone: the guard on the arms only, over the walk (its weight is set by the script)
		AvatarMask arms = new AvatarMask { name = "Arms" };
		for (AvatarMaskBodyPart b = 0; b < AvatarMaskBodyPart.LastBodyPart; b++)
			arms.SetHumanoidBodyPartActive(b, b == AvatarMaskBodyPart.LeftArm || b == AvatarMaskBodyPart.RightArm || b == AvatarMaskBodyPart.LeftFingers || b == AvatarMaskBodyPart.RightFingers);
		AssetDatabase.AddObjectToAsset(arms, ac);
		AnimatorStateMachine am = new AnimatorStateMachine { name = "Arms", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(am, ac);
		AnimatorState ag = am.AddState("Arms Guard"); ag.motion = Get("Punch_Jab"); ag.speed = 0f;
		ac.AddLayer(new AnimatorControllerLayer { name = "Arms", stateMachine = am, avatarMask = arms, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override });
		Debug.Log("TOSAKANA-LOCO fight states " + fights + " of " + Fights.GetLength(0));
		AnimatorControllerLayer[] layers = ac.layers; layers[0].iKPass = false; ac.layers = layers;   // (foot IK is done after the animation, in MetaHumanMotion)
		EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
		Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "TOSAKANA-LOCO controller: {0} clips found; speeds walk {1:0.00}, jog {2:0.00}, sprint {3:0.00}, carry {4:0.00} m/s; avatars {5}",
			all.Count, Speed(w), Speed(j), Speed(s), Speed(wc), AvatarState()));
	}

	static string AvatarState()
	{
		string r = "";
		foreach (string f in Files) { Avatar a = AssetDatabase.LoadAssetAtPath<Avatar>(f); r += (a != null && a.isValid && a.isHuman ? "ok" : "BAD") + " "; }
		return r.Trim();
	}
}
