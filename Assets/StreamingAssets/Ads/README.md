# Ad campaigns (Version 19, see Docs/SPONSORSHIP.md)

Each folder with a `campaign.json` is a campaign. The game picks one with `-adCampaign <folder>`, or F7 in the game goes to the next one, with no rebuild.

- `placeholder/`: 100 original designs, 16 made-up brands (made by `tools/ads/make_placeholder_ads.py`)
- `exclusive_kin_mobile/`: demo of a founding-partner package; one made-up brand in every slot

**To add a real sponsor (only with a signed written license):**
1. Make a new folder, e.g. `sponsor_<company>/`.
2. Put in it the pictures (JPG or PNG, 3:1, e.g. 1920 x 640).
3. Add a `campaign.json` like the ones here, with `"real_brands": true` and the license reference.
4. Real-brand mock-ups for a private pitch never go into a public build.

`premium_slots.json` lists the premium LED screen locations (made by `tools/ads/make_ad_slots.py`).
