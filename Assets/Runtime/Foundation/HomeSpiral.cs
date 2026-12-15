using System;
using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Foundation
{
    // Sends the Home arrows off one after another when Play is pressed.
    public sealed class HomeSpiral : MonoBehaviour
    {
        [Tooltip("Launch order. Outer first, so each arrow opens the way for the next.")]
        [SerializeField] private HomeArrow[] arrows;
        [SerializeField, Min(.05f)] private float arrowSeconds = .45f;
        [SerializeField, Min(0)] private float stagger = .07f;
        [SerializeField] private Ease ease = Ease.InQuad;

        public void Launch(Action done)
        {
            AudioManager.Play(Sfx.ArrowEscape);
            var sequence = DOTween.Sequence();
            for (int i = 0; i < arrows.Length; i++)
                sequence.Insert(i * stagger, DOVirtual.Float(0, arrows[i].ExitTravel, arrowSeconds, arrows[i].Show).SetEase(ease));
            sequence.SetUpdate(true).SetLink(gameObject).OnComplete(() => done());
        }
    }
}
