# Rodong Sinmun Unspun

A small .NET service that reads an article from Rodong Sinmun, separates the few verifiable facts
from the propaganda around them, and suggests a short excerpt, the propaganda techniques it found
and an editorial note. It works behind [NK Lens](https://github.com/lucadani7/NorthKoreaLens), a site
that explains North Korea, and nothing it suggests is published until an editor reviews it.

## What is Rodong Sinmun?

Rodong Sinmun ("Workers' Newspaper", 로동신문) is the official newspaper of the Central Committee of
the Workers' Party of Korea, the party that rules North Korea. It was first published on
1 November 1945 under the name *Chongro* and took its current name in September 1946. It is
regarded as the main source of the official North Korean view on most issues, and the state news
agency KCNA quotes it constantly.

It is not an independent newspaper. It is owned by the party's Central Committee, in a country
where independent journalism is not allowed: in the 2026 World Press Freedom Index of Reporters
Without Borders, North Korea ranks 179th of 180.

## Why NK Lens needs this service

NK Lens shows articles from North Korean state media so that readers can see what the regime says,
but always labelled as propaganda and with context. A typical Rodong Sinmun article mixes one or
two facts (who visited what, where and when) with long passages of praise for the leader and the
party. Copying its opening lines as an excerpt would repeat that praise to our readers, in thirteen
languages.

For each new Rodong Sinmun article, NK Lens asks this service for:

- **an excerpt** made only of whole sentences that state facts, or no excerpt and a reason:
  `propaganda_only` (there is no factual sentence) or `text_not_found` (the Rodong Sinmun site,
  which is slow and often loads only in part, did not return the text);
- **the propaganda techniques** found in the text, such as the personality cult or triumphalism,
  which NK Lens shows to readers with a short explanation;
- **a draft editorial note** on what the article leaves out.

NK Lens stores the answer as a proposal. An editor checks it, adds sources to the note and applies
or rejects it in the admin panel. The service never writes to the NK Lens database.

## How it works

1. NK Lens imports a new article and queues a job that calls `POST /api/unspin` with its URL.
2. The service fetches the page, but only from the Rodong Sinmun hosts in `UNSPUN_ALLOWED_HOSTS`.
3. It splits the text into sentences (aware of abbreviations such as "Nov." or "Mt") and drops
   subheadings.
4. Each sentence is classified as propaganda or signal: by an ML.NET model when
   `src/RodongSinmunUnspun/Models/unspin-model.zip` exists, otherwise by a regular-expression
   baseline.
5. The signal sentences become the excerpt; the whole text is checked for propaganda techniques,
   and the note is built from the topic of the article.

The note is generated from keywords and has no sources, so it is only a starting point for the
editor.

## Running it

The service runs in Docker next to NK Lens (Laravel Sail) and joins its network, where NK Lens
reaches it at `http://unspun:8080`.

```bash
cp .env.example .env   # set UNSPUN_TOKEN to the same value as in NK Lens
docker compose up -d --build api
```

The API is also published on `127.0.0.1:5080`, for this computer only.

| Variable | Purpose |
| --- | --- |
| `UNSPUN_TOKEN` | Shared secret NK Lens sends in the `X-Unspun-Token` header. Required for every `/api` route when set. |
| `UNSPUN_ALLOWED_HOSTS` | Comma-separated hosts the service may fetch pages from. |
| `NORTHKOREALENS_PG_CONNECTION` | Used only by the trainer, to read past articles from the NK Lens database. |

### Endpoints

- `GET /`: service status and the list of endpoints.
- `POST /api/unspin`: body `{"url": "…"}` or `{"rawText": "…"}`; add `?debug=true` to see how each
  sentence was classified. The answer uses camelCase keys: `excerpt`, `detectedTechniques`,
  `suggestedEditorialNote`, `noExcerptReason`, and others.
- `GET /api/feed` and `GET /rss.xml`: the latest analysed articles that had at least one factual
  sentence.

### Training the model

```bash
docker compose run --rm trainer
```

The trainer reads past Rodong Sinmun articles from the NK Lens database and writes
`unspin-model.zip`, which the API loads (and reloads when it changes). Its labels still come from
the regular-expression baseline, so a set of sentences labelled by hand would make the model much
better.

## Project layout

- `src/RodongSinmunUnspun`: the ASP.NET Core API.
- `src/RodongSinmunUnspun.Trainer`: the ML.NET trainer.
- `src/RodongSinmunUnspun.Contracts`: types shared by the two.

## Sources

- [Rodong Sinmun, Wikipedia](https://en.wikipedia.org/wiki/Rodong_Sinmun)
- [The Rodong Sinmun, NK News](https://nknews.org/?p=807397)
- [Rodong Sinmun, State Media Monitor](https://statemediamonitor.com/2025/08/rodong-sinmun/)
- [2026 RSF Index: press freedom at a 25-year low, Reporters Without Borders](https://rsf.org/en/2026-rsf-index-press-freedom-25-year-low)

## License

Apache License 2.0, see [LICENSE](LICENSE).
