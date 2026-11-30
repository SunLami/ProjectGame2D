using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Authored notes shown by GameEncyclopediaUI. Content only: no progress, no save data.</summary>
[CreateAssetMenu(fileName = "GameEncyclopedia", menuName = "Game/Encyclopedia/Encyclopedia Definition")]
public sealed class GameEncyclopediaDefinition : ScriptableObject
{
    [Serializable]
    public sealed class Page
    {
        [SerializeField] private string _title;
        [SerializeField, TextArea(6, 30)] private string _body;
        [SerializeField] private Sprite _image;

        public string Title => _title;
        public string Body => _body;
        public Sprite Image => _image;
    }

    [SerializeField] private Page[] _pages;

    public IReadOnlyList<Page> Pages => _pages ?? Array.Empty<Page>();
}
