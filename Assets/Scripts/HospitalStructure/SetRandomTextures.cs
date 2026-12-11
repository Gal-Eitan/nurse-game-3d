using UnityEngine;

[RequireComponent(typeof(Terrain))]
public class SetRandomTextures : MonoBehaviour
{
    [Header("Floor Dimensions")]
    public int gridSize = 32;          // Number of tiles per side (Must be Power of 2: 8, 16, 32, 64)
    public float tileSize = 1f;        // Size of 1 square in meters

    [Header("Edge Sharpness")]
    public int pixelsPerTile = 8;      // Higher = sharper edges (Must be Power of 2: 4, 8, 16)

    [Header("Your 3 Tile Textures")]
    public Texture2D[] textures;

    void Start()
    {
        Terrain terrain = GetComponent<Terrain>();
        TerrainData terrainData = terrain.terrainData;

        // 1. Set exact world size of the terrain (fixes the huge 1000x1000 default size)
        float totalWorldSize = gridSize * tileSize;
        terrainData.heightmapResolution = gridSize + 1;
        terrainData.size = new Vector3(totalWorldSize, 10f, totalWorldSize);

        // 2. Multiply alphamapResolution so each square gets a block of pixels (sharpens edges)
        int totalAlphaRes = gridSize * pixelsPerTile;
        terrainData.alphamapResolution = totalAlphaRes;

        // 3. Setup TerrainLayers so each texture fits 1 tile
        TerrainLayer[] layers = new TerrainLayer[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            layers[i] = new TerrainLayer();
            layers[i].diffuseTexture = textures[i];
            layers[i].tileSize = new Vector2(tileSize, tileSize);
            layers[i].smoothness = 0f; // Removes plastic shine
            layers[i].metallic = 0f;
        }
        terrainData.terrainLayers = layers;

        // 4. Fill each tile's block of pixels with 100% of its chosen texture
        int numLayers = layers.Length;
        float[,,] splatmap = new float[totalAlphaRes, totalAlphaRes, numLayers];

        for (int tileZ = 0; tileZ < gridSize; tileZ++)
        {
            for (int tileX = 0; tileX < gridSize; tileX++)
            {
                int chosenTexture = GetTextureForTile(tileX, tileZ, numLayers);

                // Paint the entire pixelsPerTile x pixelsPerTile block for this square
                for (int py = 0; py < pixelsPerTile; py++)
                {
                    for (int px = 0; px < pixelsPerTile; px++)
                    {
                        int alphaX = tileX * pixelsPerTile + px;
                        int alphaY = tileZ * pixelsPerTile + py;
                        splatmap[alphaY, alphaX, chosenTexture] = 1f;
                    }
                }
            }
        }

        // 5. Apply to Terrain
        terrainData.SetAlphamaps(0, 0, splatmap);
    }

    // Put your tile pattern logic here
    private int GetTextureForTile(int x, int z, int totalTextures)
    {
        return Random.Range(0, totalTextures);
        //return (x + z) % totalTextures;
    }
}
