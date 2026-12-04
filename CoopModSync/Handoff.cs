using System.Reflection;

public class Handoff
{
	public string Mod;

	public MethodInfo Held;

	public MethodInfo HeldName;

	public MethodInfo Take;

	public MethodInfo Give;

	public MethodInfo HeldModel;

	public MethodInfo HeldBone;

	public MethodInfo HeldAttach;

	public MethodInfo HeldRotationOrder;

	public MethodInfo SetCanGive;

	public MethodInfo TakeGiveRequest;

	public bool Ok = true;

	public int SentModel;

	public int SentBone;

	public int SentOrder;

	public float[] SentAt;

	public bool SentOnce;

	public int NextResend;

	public int WantModel;

	public int WantBone;

	public int WantOrder;

	public float[] WantAt;

	public int Prop;

	public int PropPed;

	public int LoadModel;

	public int LoadUntil;

	public int FailedModel;
}
