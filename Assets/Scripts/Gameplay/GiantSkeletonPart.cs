using UnityEngine;

public sealed class GiantSkeletonPart : MonoBehaviour
{
    public int Health { get; private set; }
    public bool Broken => Health == 0;
    public SphereCollider Target { get; private set; }
    private GiantSkeletonBoss boss;
    private Renderer[] pieces;
    private MaterialPropertyBlock[] originals;
    private MaterialPropertyBlock tint;
    private float clearTime;

    internal void Configure(GiantSkeletonBoss owner, Renderer[] renderers, int hits, float radius)
    {
        boss = owner;
        Health = hits;
        pieces = renderers;
        Target = gameObject.AddComponent<SphereCollider>();
        Target.isTrigger = true;
        Target.radius = radius;
        Target.enabled = false;
        tint = new MaterialPropertyBlock();
        originals = new MaterialPropertyBlock[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            originals[i] = new MaterialPropertyBlock();
            pieces[i].GetPropertyBlock(originals[i]);
        }
    }

    internal void Place(Vector3 position, bool vulnerable)
    {
        transform.position = position;
        Target.enabled = vulnerable && !Broken;
    }

    public void Hit(int damage, Vector3 source)
    {
        if (Broken || !Target.enabled || damage <= 0) return;
        Health = Mathf.Max(0, Health - damage);
        boss.PlayHitSound(this);
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].GetPropertyBlock(tint);
            tint.SetColor("_BaseColor", new Color(1f, 0.1f, 0.1f));
            tint.SetColor("_Color", new Color(1f, 0.1f, 0.1f));
            pieces[i].SetPropertyBlock(tint);
        }
        clearTime = Time.time + 0.15f;
        if (!Broken) return;
        Target.enabled = false;
        for (int i = 0; i < pieces.Length; i++)
            pieces[i] = boss.Scatter(pieces[i], source);
        boss.PartBroken(this, source);
    }

    private void Update()
    {
        if (clearTime == 0f || Time.time < clearTime) return;
        for (int i = 0; i < pieces.Length; i++)
            pieces[i].SetPropertyBlock(originals[i].isEmpty ? null : originals[i]);
        clearTime = 0f;
    }
}
