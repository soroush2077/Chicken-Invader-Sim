using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class ParallaxStrip : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer firstTile;
        [SerializeField] private SpriteRenderer secondTile;
        [Tooltip("Downward scroll speed in world units per second.")]
        [SerializeField, Min(0f)] private float scrollSpeed = 0.4f;
        private Vector3 origin;
        private float height;
        private float offset;

        private void Start()
        {
            if (firstTile == null || secondTile == null || firstTile == secondTile ||
                firstTile.sprite == null || secondTile.sprite != firstTile.sprite ||
                !Mathf.Approximately(firstTile.bounds.size.y, secondTile.bounds.size.y) ||
                firstTile.bounds.size.y <= 0f)
            {
                Debug.LogError("Parallax Strip needs two copies of the same sprite at the same scale.", this);
                enabled = false;
                return;
            }
            origin = firstTile.transform.position;
            height = firstTile.bounds.size.y;
            PlaceTiles();
        }

        private void Update()
        {
            offset = Mathf.Repeat(offset + scrollSpeed * Time.deltaTime, height);
            PlaceTiles();
        }

        private void PlaceTiles()
        {
            firstTile.transform.position = origin - Vector3.up * offset;
            secondTile.transform.position = firstTile.transform.position + Vector3.up * height;
        }
    }
}
