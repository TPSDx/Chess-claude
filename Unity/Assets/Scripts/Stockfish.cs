using System;
using System.Collections;
using UnityEngine;

// Без встроенного UCI-бинарника Stockfish отключён.
// Игра использует локальный minimax из Pos.Best(), без сети и внешних процессов.
public class Stockfish {
    public string Error { get; private set; } = "Stockfish не встроен; используется локальный minimax";
    public Stockfish() { }

    public IEnumerator Think(Pos pos, Action<Move> done) {
        yield break;
    }
}
